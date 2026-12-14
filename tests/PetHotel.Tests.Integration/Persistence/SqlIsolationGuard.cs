using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Tests.Integration.Persistence;

public sealed record SqlIsolationSettings(
    string? RuntimeConnectionString,
    string? MigratorConnectionString,
    string? AllowOptInFlag,
    string? ExpectedMarkerId,
    string? ExpectedContainerId,
    string? ExpectedDockerSession)
{
    public static SqlIsolationSettings FromEnvironment() => new(
        Environment.GetEnvironmentVariable(SqlIsolationGuard.RuntimeConnectionEnvVar),
        Environment.GetEnvironmentVariable(SqlIsolationGuard.MigratorConnectionEnvVar),
        Environment.GetEnvironmentVariable(SqlIsolationGuard.AllowOptInEnvVar),
        Environment.GetEnvironmentVariable(SqlIsolationGuard.IsolationMarkerEnvVar),
        Environment.GetEnvironmentVariable(SqlIsolationGuard.ContainerIdEnvVar),
        Environment.GetEnvironmentVariable(SqlIsolationGuard.DockerSessionEnvVar));
}

public static class SqlIsolationGuard
{
    public const string RuntimeConnectionEnvVar = "PETHOTEL_TEST_SQL";
    public const string MigratorConnectionEnvVar = "PETHOTEL_TEST_SQL_MIGRATOR";
    public const string AllowOptInEnvVar = "PETHOTEL_ALLOW_ISOLATED_SQL_TESTS";
    public const string IsolationMarkerEnvVar = "PETHOTEL_TEST_ISOLATION_ID";
    public const string ContainerIdEnvVar = "PETHOTEL_TEST_CONTAINER_ID";
    public const string DockerSessionEnvVar = "PETHOTEL_TEST_DOCKER_SESSION";
    public const string ExtendedPropertyName = "PetHotel.TestEnvironmentId";

    public const string ApprovedHost = "127.0.0.1";
    public const int ApprovedSourcePort = 14334;
    public const int ApprovedClonePort = 14335;
    public const string ExpectedComposeProject = "pethotel-dba001-test";
    public const string PinnedSqlImageDigest =
        "mcr.microsoft.com/mssql/server@sha256:b1395aa51b4ec39981883560f1379ea9eba2a1c0719bf8e6477902769316bb79";

    private static readonly HashSet<string> AllowedConnectionKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "server",
        "data source",
        "addr",
        "address",
        "network address",
        "database",
        "initial catalog",
        "user id",
        "uid",
        "user",
        "password",
        "pwd",
        "encrypt",
        "trustservercertificate",
        "trust server certificate",
        "connect timeout",
        "connection timeout",
        "timeout",
        "command timeout",
        "connectretrycount",
        "connect retry count",
        "pooling",
        "min pool size",
        "max pool size",
        "multipleactiveresultsets",
        "application name"
    };

    private sealed class VerifiedConnectionTracker
    {
        public readonly object SyncRoot = new();
        public Guid VerifiedClientConnectionId;
        public int Port;
        public Guid VerifiedMarker;
        public string VerifiedContainerId = string.Empty;
        public string VerifiedPhysicalHostname = string.Empty;
        public bool RequireAppPrincipal;
        public bool GuardOpeningInProgress;
        public Func<SqlIsolationSettings>? SettingsProvider;
        public bool StateHandlerAttached;
    }

    private static readonly ConditionalWeakTable<SqlConnection, VerifiedConnectionTracker> Trackers = new();

    public sealed record ApprovedDockerSpec(
        int Port,
        string ContainerName,
        string VolumeName,
        string NetworkName,
        bool MarkerMustEqualSessionLabel);

    public sealed record VerifiedDockerIdentity(
        string ContainerId,
        string ContainerName,
        string ContainerHostname,
        string SessionLabel,
        int HostPort);

    public static ApprovedDockerSpec GetApprovedDockerSpec(int port) => port switch
    {
        ApprovedSourcePort => new ApprovedDockerSpec(
            ApprovedSourcePort,
            "pethotel-dba001-test-sql",
            "pethotel-dba001-test_sql-data",
            "pethotel-dba001-test_network",
            MarkerMustEqualSessionLabel: true),
        ApprovedClonePort => new ApprovedDockerSpec(
            ApprovedClonePort,
            "pethotel-dba001-test-clone",
            "pethotel-dba001-test_clone-data",
            "pethotel-dba001-test_clone-network",
            MarkerMustEqualSessionLabel: false),
        _ => throw new InvalidOperationException(
            $"Fail-closed SQL guard: port {port} is not on the approved isolated test port allowlist ({ApprovedSourcePort}, {ApprovedClonePort}).")
    };

    public static (string CanonicalConnectionString, int Port, Guid ExpectedMarker) ValidateIsolatedEndpointOffline(
        string? runtimeConnectionString,
        string? allowFlag,
        string? expectedMarkerId)
    {
        if (string.IsNullOrWhiteSpace(runtimeConnectionString))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: {RuntimeConnectionEnvVar} must be explicitly configured.");
        }

        ValidateAllowedRawKeywordsOnly(runtimeConnectionString);

        string validated;
        try
        {
            validated = PetHotelConnection.Validate(runtimeConnectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or KeyNotFoundException)
        {
            throw new InvalidOperationException("Fail-closed SQL guard: invalid runtime SQL connection string format.");
        }

        if (!string.Equals(allowFlag?.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: set {AllowOptInEnvVar}=true before running SQL integration tests.");
        }

        if (!Guid.TryParse(expectedMarkerId?.Trim(), out var markerGuid) || markerGuid == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: {IsolationMarkerEnvVar} must be a valid non-empty GUID matching {ExtendedPropertyName}.");
        }

        var builder = new SqlConnectionStringBuilder(validated);
        RejectNonEnvelopeTransportOrRoutingOptions(builder, "PETHOTEL_TEST_SQL");

        if (!string.Equals(builder.InitialCatalog, "PetHotel", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: InitialCatalog must be exact 'PetHotel'.");
        }

        if (!string.Equals(builder.UserID, "pethotel_app", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: runtime SQL connection must authenticate strictly as least-privilege user 'pethotel_app'.");
        }

        if (string.IsNullOrWhiteSpace(builder.Password))
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: runtime SQL connection must specify a non-empty SQL password.");
        }

        var port = ValidateIsolatedDataSource(builder);
        var canonical = BuildCanonicalConnectionString(builder, port);
        return (canonical, port, markerGuid);
    }

    public static int ValidateIsolatedDataSource(SqlConnectionStringBuilder builder)
    {
        var raw = (builder.DataSource ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(raw))
        {
            throw new InvalidOperationException("Fail-closed SQL guard: DataSource cannot be empty.");
        }

        if (raw.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
        {
            raw = raw[4..].Trim();
        }

        // Reject named instances, pipes (np:), shared memory (lpc:), DAC (admin:), IPv6 brackets, or extra colons/slashes
        if (raw.IndexOfAny(['\\', '/', ':', ' ', '\t']) >= 0)
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: host aliases, named instances, whitespace, or protocol overrides in DataSource are strictly forbidden.");
        }

        var parts = raw.Split(',');
        if (parts.Length != 2)
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: isolated test SQL Server must use exact '127.0.0.1,<port>' format.");
        }

        var host = parts[0];
        var portText = parts[1];

        if (!string.Equals(host, ApprovedHost, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: host '{host}' is not allowlisted. Only exact '{ApprovedHost}' is permitted (aliases like localhost, ., (local), ::1, or container names are blocked).");
        }

        if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            || (port != ApprovedSourcePort && port != ApprovedClonePort))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: port '{portText}' is not allowlisted. Only approved isolated test ports {ApprovedSourcePort} and {ApprovedClonePort} are permitted.");
        }

        return port;
    }

    public static string ValidateMigratorConnectionOffline(
        string validatedRuntimeConnectionString,
        string? migratorConnectionString)
    {
        ValidateAllowedRawKeywordsOnly(validatedRuntimeConnectionString);
        var runtimeBuilder = new SqlConnectionStringBuilder(validatedRuntimeConnectionString);
        RejectNonEnvelopeTransportOrRoutingOptions(runtimeBuilder, "PETHOTEL_TEST_SQL");
        var runtimePort = ValidateIsolatedDataSource(runtimeBuilder);

        if (string.IsNullOrWhiteSpace(migratorConnectionString))
        {
            return BuildCanonicalConnectionString(runtimeBuilder, runtimePort);
        }

        ValidateAllowedRawKeywordsOnly(migratorConnectionString);

        SqlConnectionStringBuilder migratorBuilder;
        try
        {
            migratorBuilder = new SqlConnectionStringBuilder(migratorConnectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or KeyNotFoundException)
        {
            throw new InvalidOperationException("Fail-closed SQL guard: invalid PETHOTEL_TEST_SQL_MIGRATOR format.");
        }

        RejectNonEnvelopeTransportOrRoutingOptions(migratorBuilder, "PETHOTEL_TEST_SQL_MIGRATOR");

        if (string.IsNullOrWhiteSpace(migratorBuilder.UserID) || string.IsNullOrWhiteSpace(migratorBuilder.Password))
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: PETHOTEL_TEST_SQL_MIGRATOR must specify explicit credentials.");
        }

        var migratorPort = ValidateIsolatedDataSource(migratorBuilder);
        if (migratorPort != runtimePort
            || !string.Equals(migratorBuilder.InitialCatalog, "PetHotel", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: PETHOTEL_TEST_SQL_MIGRATOR must target the exact same allowlisted 127.0.0.1,<port> and PetHotel database as PETHOTEL_TEST_SQL.");
        }

        return BuildCanonicalConnectionString(migratorBuilder, migratorPort);
    }

    private static void ValidateAllowedRawKeywordsOnly(string rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException("Fail-closed SQL guard: connection string cannot be empty.");
        }

        var i = 0;
        var len = rawConnectionString.Length;
        while (i < len)
        {
            while (i < len && (char.IsWhiteSpace(rawConnectionString[i]) || rawConnectionString[i] == ';'))
            {
                i++;
            }

            if (i >= len)
            {
                break;
            }

            var keyStart = i;
            while (i < len && rawConnectionString[i] != '=' && rawConnectionString[i] != ';')
            {
                i++;
            }

            if (i >= len || rawConnectionString[i] != '=')
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: malformed key-value segment in connection string.");
            }

            var rawKey = rawConnectionString[keyStart..i].Trim();
            // SqlConnectionStringBuilder normalizes doubled '=' in keys, disallow empty or unapproved keys
            if (string.IsNullOrEmpty(rawKey) || !AllowedConnectionKeywords.Contains(rawKey))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: connection string option '{rawKey}' is outside the strict isolated SQL transport allowlist (routing/failover/auth overrides are forbidden).");
            }

            i++; // skip '='
            while (i < len && char.IsWhiteSpace(rawConnectionString[i]))
            {
                i++;
            }

            if (i < len && (rawConnectionString[i] == '"' || rawConnectionString[i] == '\''))
            {
                var quote = rawConnectionString[i++];
                while (i < len)
                {
                    if (rawConnectionString[i] == quote)
                    {
                        if (i + 1 < len && rawConnectionString[i + 1] == quote)
                        {
                            i += 2;
                            continue;
                        }

                        i++;
                        break;
                    }

                    i++;
                }
            }
            else
            {
                while (i < len && rawConnectionString[i] != ';')
                {
                    i++;
                }
            }
        }
    }

    private static void RejectNonEnvelopeTransportOrRoutingOptions(SqlConnectionStringBuilder builder, string sourceName)
    {
        if (builder.ShouldSerialize("ConnectRetryCount") && builder.ConnectRetryCount != 0)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): implicit session recovery is forbidden; ConnectRetryCount must be zero.");
        }

        if (builder.IntegratedSecurity)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): Integrated Security / Windows Authentication is forbidden for isolated container SQL tests.");
        }

        if (!string.IsNullOrEmpty(builder.AttachDBFilename))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): AttachDBFilename / LocalDB file attachment is forbidden.");
        }

        if (!string.IsNullOrWhiteSpace(builder.FailoverPartner))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): Failover Partner routing is strictly forbidden.");
        }

        if (builder.MultiSubnetFailover)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): MultiSubnetFailover routing is strictly forbidden.");
        }

        if (builder.ApplicationIntent != ApplicationIntent.ReadWrite)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): ApplicationIntent routing override is strictly forbidden.");
        }

        if (builder.UserInstance)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): User Instance routing is strictly forbidden.");
        }

        if (builder.Authentication is not (SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): non-SQL-password authentication modes are strictly forbidden.");
        }

        if (!string.IsNullOrWhiteSpace(builder.ServerSPN)
            || !string.IsNullOrWhiteSpace(builder.FailoverPartnerSPN)
            || !string.IsNullOrWhiteSpace(builder.HostNameInCertificate)
            || !string.IsNullOrWhiteSpace(builder.EnclaveAttestationUrl))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard ({sourceName}): SPN, certificate hostname, or enclave overrides are strictly forbidden.");
        }
    }

    private static string BuildCanonicalConnectionString(SqlConnectionStringBuilder validatedBuilder, int port)
    {
        var canonical = new SqlConnectionStringBuilder
        {
            DataSource = $"tcp:{ApprovedHost},{port}",
            InitialCatalog = "PetHotel",
            UserID = validatedBuilder.UserID,
            Password = validatedBuilder.Password,
            Encrypt = validatedBuilder.Encrypt,
            TrustServerCertificate = validatedBuilder.TrustServerCertificate,
            ConnectTimeout = validatedBuilder.ConnectTimeout,
            Pooling = false,
            // Provider-internal idle recovery bypasses EF open interceptors and suppresses StateChange.
            // Every new physical session must instead enter through the full isolation verification path.
            ConnectRetryCount = 0
        };
        return canonical.ConnectionString;
    }

    public static VerifiedDockerIdentity ValidateDockerInspectPayload(
        string? dockerInspectJson,
        int expectedPort,
        Guid expectedMarkerGuid,
        string? expectedContainerId = null,
        string? expectedDockerSession = null)
    {
        var spec = GetApprovedDockerSpec(expectedPort);

        if (string.IsNullOrWhiteSpace(dockerInspectJson))
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: empty docker inspect output; target container could not be verified.");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(dockerInspectJson);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: malformed docker inspect JSON; target container could not be verified.");
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() != 1)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: docker inspect must return exactly one verified container object.");
            }

            var root = doc.RootElement[0];
            var containerId = root.TryGetProperty("Id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
            var rawName = root.TryGetProperty("Name", out var nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;
            var containerName = rawName.TrimStart('/');

            if (string.IsNullOrWhiteSpace(containerId) || containerId.Length < 12)
            {
                throw new InvalidOperationException("Fail-closed SQL guard: missing Docker container ID.");
            }

            if (!string.Equals(containerName, spec.ContainerName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: expected Docker container '{spec.ContainerName}', found '{containerName}'.");
            }

            if (!string.IsNullOrWhiteSpace(expectedContainerId)
                && !string.Equals(containerId, expectedContainerId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: Docker container ID did not match pinned PETHOTEL_TEST_CONTAINER_ID.");
            }

            if (!root.TryGetProperty("State", out var state)
                || !string.Equals(state.TryGetProperty("Status", out var st) ? st.GetString() : null, "running", StringComparison.Ordinal)
                || !state.TryGetProperty("Health", out var health)
                || !string.Equals(health.TryGetProperty("Status", out var hst) ? hst.GetString() : null, "healthy", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: container '{spec.ContainerName}' must be running and healthy.");
            }

            if (!root.TryGetProperty("Config", out var config))
            {
                throw new InvalidOperationException("Fail-closed SQL guard: missing Docker Config metadata.");
            }

            var hostname = config.TryGetProperty("Hostname", out var hostProp) ? hostProp.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(hostname))
            {
                throw new InvalidOperationException("Fail-closed SQL guard: missing Docker Config.Hostname.");
            }

            var configImage = config.TryGetProperty("Image", out var imgProp) ? imgProp.GetString() ?? string.Empty : string.Empty;
            if (!string.Equals(configImage, PinnedSqlImageDigest, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: container image '{configImage}' does not match pinned D2 SQL Server digest.");
            }

            if (!config.TryGetProperty("Labels", out var labels))
            {
                throw new InvalidOperationException("Fail-closed SQL guard: missing Docker Config.Labels.");
            }

            var composeProject = labels.TryGetProperty("com.docker.compose.project", out var projProp)
                ? projProp.GetString()
                : null;
            if (!string.Equals(composeProject, ExpectedComposeProject, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: compose project '{composeProject}' != '{ExpectedComposeProject}'.");
            }

            var sessionLabel = labels.TryGetProperty("pethotel.d2.session", out var sessProp)
                ? sessProp.GetString() ?? string.Empty
                : string.Empty;
            if (!Guid.TryParse(sessionLabel, out var sessionGuid) || sessionGuid == Guid.Empty)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: container is missing valid GUID label 'pethotel.d2.session'.");
            }

            if (spec.MarkerMustEqualSessionLabel && sessionGuid != expectedMarkerGuid)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: source container session label 'pethotel.d2.session' did not match PETHOTEL_TEST_ISOLATION_ID.");
            }

            if (!string.IsNullOrWhiteSpace(expectedDockerSession))
            {
                if (!Guid.TryParse(expectedDockerSession.Trim(), out var expectedSessGuid) || expectedSessGuid != sessionGuid)
                {
                    throw new InvalidOperationException(
                        "Fail-closed SQL guard: container session label did not match PETHOTEL_TEST_DOCKER_SESSION.");
                }
            }

            if (!root.TryGetProperty("Mounts", out var mounts) || mounts.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("Fail-closed SQL guard: missing Docker Mounts metadata.");
            }

            JsonElement? mssqlMount = null;
            foreach (var m in mounts.EnumerateArray())
            {
                var dest = m.TryGetProperty("Destination", out var dProp) ? dProp.GetString() : null;
                if (string.Equals(dest, "/var/opt/mssql", StringComparison.Ordinal))
                {
                    if (mssqlMount is not null)
                    {
                        throw new InvalidOperationException("Fail-closed SQL guard: multiple /var/opt/mssql mounts detected.");
                    }

                    mssqlMount = m;
                }
            }

            if (mssqlMount is null
                || !string.Equals(mssqlMount.Value.TryGetProperty("Type", out var mtProp) ? mtProp.GetString() : null, "volume", StringComparison.Ordinal)
                || !string.Equals(mssqlMount.Value.TryGetProperty("Name", out var mnProp) ? mnProp.GetString() : null, spec.VolumeName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: /var/opt/mssql must be backed exclusively by isolated volume '{spec.VolumeName}'.");
            }

            if (!root.TryGetProperty("NetworkSettings", out var netSettings)
                || !netSettings.TryGetProperty("Networks", out var networks)
                || networks.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("Fail-closed SQL guard: missing Docker NetworkSettings.Networks.");
            }

            var attachedNetworks = networks.EnumerateObject().Select(p => p.Name).ToList();
            if (attachedNetworks.Count != 1 || !string.Equals(attachedNetworks[0], spec.NetworkName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: container must attach exclusively to isolated network '{spec.NetworkName}'.");
            }

            if (!root.TryGetProperty("HostConfig", out var hostConfig)
                || !hostConfig.TryGetProperty("PortBindings", out var portBindings)
                || !portBindings.TryGetProperty("1433/tcp", out var tcpBindings)
                || tcpBindings.ValueKind != JsonValueKind.Array
                || tcpBindings.GetArrayLength() != 1)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: container must expose a single 1433/tcp port binding.");
            }

            var binding = tcpBindings[0];
            var hostIp = binding.TryGetProperty("HostIp", out var hipProp) ? hipProp.GetString() : null;
            var hostPort = binding.TryGetProperty("HostPort", out var hpProp) ? hpProp.GetString() : null;
            if (!string.Equals(hostIp, ApprovedHost, StringComparison.Ordinal)
                || !string.Equals(hostPort, expectedPort.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: container port binding must be exact '{ApprovedHost}:{expectedPort}', found '{hostIp}:{hostPort}'.");
            }

            return new VerifiedDockerIdentity(
                containerId,
                containerName,
                hostname,
                sessionGuid.ToString("D"),
                expectedPort);
        }
    }

    public static void ValidateResourceSessionLabelPayload(
        string? inspectJson,
        string resourceKind,
        string expectedResourceName,
        string expectedSessionGuid)
    {
        if (string.IsNullOrWhiteSpace(inspectJson))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: empty docker {resourceKind} inspect payload for '{expectedResourceName}'.");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(inspectJson);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: malformed docker {resourceKind} inspect JSON for '{expectedResourceName}'.");
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() != 1)
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: docker {resourceKind} inspect must return exactly one object for '{expectedResourceName}'.");
            }

            var root = doc.RootElement[0];
            var name = root.TryGetProperty("Name", out var nProp) ? nProp.GetString() : null;
            if (!string.Equals(name, expectedResourceName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: expected {resourceKind} '{expectedResourceName}', found '{name}'.");
            }

            if (!root.TryGetProperty("Labels", out var labels)
                || labels.ValueKind != JsonValueKind.Object
                || !labels.TryGetProperty("pethotel.d2.session", out var sessProp)
                || !string.Equals(sessProp.GetString(), expectedSessionGuid, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: isolated {resourceKind} '{expectedResourceName}' session label did not match verified session.");
            }
        }
    }

    public static async Task<VerifiedDockerIdentity> VerifyExternalDockerTargetAsync(
        int port,
        Guid expectedMarkerGuid,
        string? expectedContainerId = null,
        string? expectedDockerSession = null,
        CancellationToken cancellationToken = default)
    {
        var spec = GetApprovedDockerSpec(port);

        var containerJson = await RunDockerInspectAsync(["inspect", spec.ContainerName], cancellationToken);
        var identity = ValidateDockerInspectPayload(
            containerJson,
            port,
            expectedMarkerGuid,
            expectedContainerId,
            expectedDockerSession);

        var volumeJson = await RunDockerInspectAsync(["volume", "inspect", spec.VolumeName], cancellationToken);
        ValidateResourceSessionLabelPayload(volumeJson, "volume", spec.VolumeName, identity.SessionLabel);

        var networkJson = await RunDockerInspectAsync(["network", "inspect", spec.NetworkName], cancellationToken);
        ValidateResourceSessionLabelPayload(networkJson, "network", spec.NetworkName, identity.SessionLabel);

        return identity;
    }

    public static VerifiedDockerIdentity VerifyExternalDockerTargetSync(
        int port,
        Guid expectedMarkerGuid,
        string? expectedContainerId = null,
        string? expectedDockerSession = null)
    {
        var spec = GetApprovedDockerSpec(port);

        var containerJson = RunDockerInspectSync(["inspect", spec.ContainerName]);
        var identity = ValidateDockerInspectPayload(
            containerJson,
            port,
            expectedMarkerGuid,
            expectedContainerId,
            expectedDockerSession);

        var volumeJson = RunDockerInspectSync(["volume", "inspect", spec.VolumeName]);
        ValidateResourceSessionLabelPayload(volumeJson, "volume", spec.VolumeName, identity.SessionLabel);

        var networkJson = RunDockerInspectSync(["network", "inspect", spec.NetworkName]);
        ValidateResourceSessionLabelPayload(networkJson, "network", spec.NetworkName, identity.SessionLabel);

        return identity;
    }

    public static Task<SqlConnection> OpenVerifiedRuntimeConnectionAsync(
        Func<SqlIsolationSettings>? settingsProvider = null,
        CancellationToken cancellationToken = default) =>
        OpenVerifiedConnectionCoreAsync(
            settingsProvider ?? SqlIsolationSettings.FromEnvironment,
            useCatalogMigratorCredentials: false,
            cancellationToken);

    public static Task<SqlConnection> OpenVerifiedCatalogConnectionAsync(
        Func<SqlIsolationSettings>? settingsProvider = null,
        CancellationToken cancellationToken = default) =>
        OpenVerifiedConnectionCoreAsync(
            settingsProvider ?? SqlIsolationSettings.FromEnvironment,
            useCatalogMigratorCredentials: true,
            cancellationToken);

    public static IInterceptor[] CreateEfCoreInterceptors(Func<SqlIsolationSettings>? settingsProvider = null)
    {
        var provider = settingsProvider ?? SqlIsolationSettings.FromEnvironment;
        return
        [
            new IsolatedSqlConnectionInterceptor(provider),
            new IsolatedSqlCommandGuardInterceptor(provider)
        ];
    }

    public static bool HasValidLiveSessionStamp(
        SqlConnection connection,
        SqlIsolationSettings currentSettings,
        bool requireAppPrincipal = true)
    {
        if (connection.State != ConnectionState.Open || connection.ClientConnectionId == Guid.Empty)
        {
            return false;
        }

        var (_, expectedPort, expectedMarker) = ValidateIsolatedEndpointOffline(
            currentSettings.RuntimeConnectionString,
            currentSettings.AllowOptInFlag,
            currentSettings.ExpectedMarkerId);

        if (!Trackers.TryGetValue(connection, out var tracker))
        {
            return false;
        }

        lock (tracker.SyncRoot)
        {
            if (tracker.VerifiedClientConnectionId != connection.ClientConnectionId
                || tracker.Port != expectedPort
                || tracker.VerifiedMarker != expectedMarker
                || (requireAppPrincipal && !tracker.RequireAppPrincipal))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(currentSettings.ExpectedContainerId)
                && !string.Equals(tracker.VerifiedContainerId, currentSettings.ExpectedContainerId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }
    }

    private static async Task<SqlConnection> OpenVerifiedConnectionCoreAsync(
        Func<SqlIsolationSettings> settingsProvider,
        bool useCatalogMigratorCredentials,
        CancellationToken cancellationToken)
    {
        var settings = settingsProvider();
        var (canonicalRuntime, port, expectedMarker) = ValidateIsolatedEndpointOffline(
            settings.RuntimeConnectionString,
            settings.AllowOptInFlag,
            settings.ExpectedMarkerId);

        var targetConnectionString = useCatalogMigratorCredentials
            ? ValidateMigratorConnectionOffline(canonicalRuntime, settings.MigratorConnectionString)
            : canonicalRuntime;

        var requireAppPrincipal = !useCatalogMigratorCredentials
            || string.IsNullOrWhiteSpace(settings.MigratorConnectionString);

        // 1. Live external Docker verification BEFORE opening TCP socket (never cached!)
        var dockerIdentity = await VerifyExternalDockerTargetAsync(
            port,
            expectedMarker,
            settings.ExpectedContainerId,
            settings.ExpectedDockerSession,
            cancellationToken);

        var conn = new SqlConnection(targetConnectionString);
        var tracker = AttachLifecycleGuard(conn, settingsProvider, requireAppPrincipal);

        lock (tracker.SyncRoot)
        {
            tracker.GuardOpeningInProgress = true;
        }

        try
        {
            await conn.OpenAsync(cancellationToken);

            // 2. Verify live SQL identity ON THIS EXACT OPEN CONNECTION (not a temp disposed connection!)
            await VerifyLiveSqlSessionOnOpenConnectionAsync(
                conn,
                dockerIdentity,
                expectedMarker,
                requireAppPrincipal,
                tracker,
                cancellationToken);

            return conn;
        }
        catch
        {
            await SafeCloseAndDisposeAsync(conn);
            throw;
        }
        finally
        {
            lock (tracker.SyncRoot)
            {
                tracker.GuardOpeningInProgress = false;
            }
        }
    }

    private static VerifiedConnectionTracker AttachLifecycleGuard(
        SqlConnection connection,
        Func<SqlIsolationSettings> settingsProvider,
        bool requireAppPrincipal)
    {
        var tracker = Trackers.GetOrCreateValue(connection);
        lock (tracker.SyncRoot)
        {
            tracker.SettingsProvider = settingsProvider;
            tracker.RequireAppPrincipal = requireAppPrincipal;
            if (!tracker.StateHandlerAttached)
            {
                connection.StateChange += OnGuardedConnectionStateChange;
                tracker.StateHandlerAttached = true;
            }
        }

        return tracker;
    }

    private static void OnGuardedConnectionStateChange(object sender, StateChangeEventArgs e)
    {
        if (sender is not SqlConnection sqlConn || !Trackers.TryGetValue(sqlConn, out var tracker))
        {
            return;
        }

        if (e.CurrentState != ConnectionState.Open)
        {
            lock (tracker.SyncRoot)
            {
                tracker.VerifiedClientConnectionId = Guid.Empty;
            }

            return;
        }

        bool isGuardedOpen;
        lock (tracker.SyncRoot)
        {
            isGuardedOpen = tracker.GuardOpeningInProgress;
            if (!isGuardedOpen)
            {
                tracker.VerifiedClientConnectionId = Guid.Empty;
            }
        }

        if (!isGuardedOpen)
        {
            // Never call sqlConn.Close() synchronously inside StateChange (prevents SqlClient async lock re-entrancy deadlock).
            _ = ThreadPool.UnsafeQueueUserWorkItem(
                static state =>
                {
                    try { ((SqlConnection)state!).Close(); } catch { }
                },
                sqlConn,
                preferLocal: false);

            throw new InvalidOperationException(
                "Fail-closed SQL guard: direct SqlConnection reopen without live isolation re-verification is forbidden; open connections via SqlFixture / SqlIsolationGuard or EF Core guarded interceptors.");
        }
    }

    private const string SessionIdentitySql = """
        SELECT
            CAST(CONNECTIONPROPERTY('net_transport') AS nvarchar(40)) AS NetTransport,
            CAST(CONNECTIONPROPERTY('local_tcp_port') AS int) AS LocalTcpPort,
            DB_NAME() AS CurrentDb,
            CAST(SERVERPROPERTY('ComputerNamePhysicalNetBIOS') AS nvarchar(128)) AS PhysicalHost,
            ORIGINAL_LOGIN() AS LoginName,
            USER_NAME() AS DbUserName,
            (SELECT TOP (1) CONVERT(nvarchar(128), value)
             FROM sys.extended_properties
             WHERE class = 0 AND name = N'PetHotel.TestEnvironmentId') AS MarkerValue;
        """;

    private static async Task VerifyLiveSqlSessionOnOpenConnectionAsync(
        SqlConnection openConnection,
        VerifiedDockerIdentity dockerIdentity,
        Guid expectedMarkerGuid,
        bool requireAppPrincipal,
        VerifiedConnectionTracker tracker,
        CancellationToken cancellationToken)
    {
        if (openConnection.State != ConnectionState.Open || openConnection.ClientConnectionId == Guid.Empty)
        {
            throw new InvalidOperationException("Fail-closed SQL guard: connection must be open with a valid ClientConnectionId.");
        }

        await using var cmd = openConnection.CreateCommand();
        cmd.CommandTimeout = 10;
        cmd.CommandText = SessionIdentitySql;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Fail-closed SQL guard: unable to read live SQL session identity.");
        }

        ValidateSessionIdentityRow(
            reader,
            openConnection,
            dockerIdentity,
            expectedMarkerGuid,
            requireAppPrincipal,
            tracker);
    }

    private static void VerifyLiveSqlSessionOnOpenConnectionSync(
        SqlConnection openConnection,
        VerifiedDockerIdentity dockerIdentity,
        Guid expectedMarkerGuid,
        bool requireAppPrincipal,
        VerifiedConnectionTracker tracker)
    {
        if (openConnection.State != ConnectionState.Open || openConnection.ClientConnectionId == Guid.Empty)
        {
            throw new InvalidOperationException("Fail-closed SQL guard: connection must be open with a valid ClientConnectionId.");
        }

        using var cmd = openConnection.CreateCommand();
        cmd.CommandTimeout = 10;
        cmd.CommandText = SessionIdentitySql;

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            throw new InvalidOperationException("Fail-closed SQL guard: unable to read live SQL session identity.");
        }

        ValidateSessionIdentityRow(
            reader,
            openConnection,
            dockerIdentity,
            expectedMarkerGuid,
            requireAppPrincipal,
            tracker);
    }

    private static void ValidateSessionIdentityRow(
        SqlDataReader reader,
        SqlConnection openConnection,
        VerifiedDockerIdentity dockerIdentity,
        Guid expectedMarkerGuid,
        bool requireAppPrincipal,
        VerifiedConnectionTracker tracker)
    {
        var netTransport = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
        var localTcpPort = reader.IsDBNull(1) ? -1 : reader.GetInt32(1);
        var dbName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
        var physicalHost = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
        var loginName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
        var dbUserName = reader.IsDBNull(5) ? string.Empty : reader.GetString(5);
        var actualMarker = reader.IsDBNull(6) ? string.Empty : reader.GetString(6);

        if (!string.Equals(netTransport.Trim(), "TCP", StringComparison.OrdinalIgnoreCase) || localTcpPort != 1433)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: expected container TCP:1433 transport on open session, found '{netTransport}:{localTcpPort}'.");
        }

        if (!string.Equals(dbName, "PetHotel", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: expected database 'PetHotel' on open session, found '{dbName}'.");
        }

        if (!string.Equals(physicalHost.Trim(), dockerIdentity.ContainerHostname.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: open session ComputerNamePhysicalNetBIOS ('{physicalHost}') did not match verified Docker container hostname ('{dockerIdentity.ContainerHostname}').");
        }

        if (requireAppPrincipal
            && (!string.Equals(loginName, "pethotel_app", StringComparison.Ordinal)
                || !string.Equals(dbUserName, "pethotel_app", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: expected least-privilege principal 'pethotel_app' on open session, found login='{loginName}', user='{dbUserName}'.");
        }

        if (!Guid.TryParse(actualMarker.Trim(), out var actualMarkerGuid) || actualMarkerGuid != expectedMarkerGuid)
        {
            throw new InvalidOperationException(
                $"Fail-closed SQL guard: open session extended property {ExtendedPropertyName} did not match {IsolationMarkerEnvVar}.");
        }

        lock (tracker.SyncRoot)
        {
            tracker.VerifiedClientConnectionId = openConnection.ClientConnectionId;
            tracker.Port = dockerIdentity.HostPort;
            tracker.VerifiedMarker = actualMarkerGuid;
            tracker.VerifiedContainerId = dockerIdentity.ContainerId;
            tracker.VerifiedPhysicalHostname = physicalHost.Trim();
            tracker.RequireAppPrincipal = requireAppPrincipal;
        }
    }

    private static async Task SafeCloseAndDisposeAsync(SqlConnection conn)
    {
        try
        {
            await conn.CloseAsync();
        }
        catch
        {
            // Ignore secondary close failure.
        }

        await conn.DisposeAsync();
    }

    private sealed class IsolatedSqlConnectionInterceptor(Func<SqlIsolationSettings> settingsProvider) : DbConnectionInterceptor
    {
        private sealed record PendingOpenContext(VerifiedDockerIdentity DockerIdentity, Guid ExpectedMarker);
        private readonly ConditionalWeakTable<SqlConnection, PendingOpenContext> _pendingOpens = new();

        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            var sqlConn = RequireSqlConnection(connection);
            var settings = settingsProvider();

            var (canonicalRuntime, port, expectedMarker) = ValidateIsolatedEndpointOffline(
                settings.RuntimeConnectionString,
                settings.AllowOptInFlag,
                settings.ExpectedMarkerId);

            // Also validate the DbConnection's own ConnectionString in case it was mutated directly
            var (connCanonical, connPort, _) = ValidateIsolatedEndpointOffline(
                sqlConn.ConnectionString,
                settings.AllowOptInFlag,
                settings.ExpectedMarkerId);

            if (connPort != port)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: DbConnection port did not match configured isolated SQL target.");
            }

            sqlConn.ConnectionString = string.Equals(connCanonical, canonicalRuntime, StringComparison.Ordinal)
                ? canonicalRuntime
                : connCanonical;

            var tracker = AttachLifecycleGuard(sqlConn, settingsProvider, requireAppPrincipal: true);
            lock (tracker.SyncRoot)
            {
                tracker.GuardOpeningInProgress = true;
                tracker.VerifiedClientConnectionId = Guid.Empty;
            }

            try
            {
                var dockerIdentity = VerifyExternalDockerTargetSync(
                    port,
                    expectedMarker,
                    settings.ExpectedContainerId,
                    settings.ExpectedDockerSession);

                _pendingOpens.AddOrUpdate(sqlConn, new PendingOpenContext(dockerIdentity, expectedMarker));
                return result;
            }
            catch
            {
                lock (tracker.SyncRoot)
                {
                    tracker.GuardOpeningInProgress = false;
                }

                throw;
            }
        }

        public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            var sqlConn = RequireSqlConnection(connection);
            var settings = settingsProvider();

            var (canonicalRuntime, port, expectedMarker) = ValidateIsolatedEndpointOffline(
                settings.RuntimeConnectionString,
                settings.AllowOptInFlag,
                settings.ExpectedMarkerId);

            var (connCanonical, connPort, _) = ValidateIsolatedEndpointOffline(
                sqlConn.ConnectionString,
                settings.AllowOptInFlag,
                settings.ExpectedMarkerId);

            if (connPort != port)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: DbConnection port did not match configured isolated SQL target.");
            }

            sqlConn.ConnectionString = string.Equals(connCanonical, canonicalRuntime, StringComparison.Ordinal)
                ? canonicalRuntime
                : connCanonical;

            var tracker = AttachLifecycleGuard(sqlConn, settingsProvider, requireAppPrincipal: true);
            lock (tracker.SyncRoot)
            {
                tracker.GuardOpeningInProgress = true;
                tracker.VerifiedClientConnectionId = Guid.Empty;
            }

            try
            {
                var dockerIdentity = await VerifyExternalDockerTargetAsync(
                    port,
                    expectedMarker,
                    settings.ExpectedContainerId,
                    settings.ExpectedDockerSession,
                    cancellationToken);

                _pendingOpens.AddOrUpdate(sqlConn, new PendingOpenContext(dockerIdentity, expectedMarker));
                return result;
            }
            catch
            {
                lock (tracker.SyncRoot)
                {
                    tracker.GuardOpeningInProgress = false;
                }

                throw;
            }
        }

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            var sqlConn = RequireSqlConnection(connection);
            var tracker = Trackers.GetOrCreateValue(sqlConn);
            try
            {
                if (!_pendingOpens.TryGetValue(sqlConn, out var pending))
                {
                    throw new InvalidOperationException("Fail-closed SQL guard: missing pre-open Docker verification state.");
                }

                _pendingOpens.Remove(sqlConn);
                VerifyLiveSqlSessionOnOpenConnectionSync(
                    sqlConn,
                    pending.DockerIdentity,
                    pending.ExpectedMarker,
                    requireAppPrincipal: true,
                    tracker);
            }
            catch
            {
                try { sqlConn.Close(); } catch { }
                throw;
            }
            finally
            {
                lock (tracker.SyncRoot)
                {
                    tracker.GuardOpeningInProgress = false;
                }
            }
        }

        public override async Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            var sqlConn = RequireSqlConnection(connection);
            var tracker = Trackers.GetOrCreateValue(sqlConn);
            try
            {
                if (!_pendingOpens.TryGetValue(sqlConn, out var pending))
                {
                    throw new InvalidOperationException("Fail-closed SQL guard: missing pre-open Docker verification state.");
                }

                _pendingOpens.Remove(sqlConn);
                await VerifyLiveSqlSessionOnOpenConnectionAsync(
                    sqlConn,
                    pending.DockerIdentity,
                    pending.ExpectedMarker,
                    requireAppPrincipal: true,
                    tracker,
                    cancellationToken);
            }
            catch
            {
                try { await sqlConn.CloseAsync(); } catch { }
                throw;
            }
            finally
            {
                lock (tracker.SyncRoot)
                {
                    tracker.GuardOpeningInProgress = false;
                }
            }
        }

        public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData) =>
            ClearOpenState(connection);

        public override Task ConnectionFailedAsync(
            DbConnection connection,
            ConnectionErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            ClearOpenState(connection);
            return Task.CompletedTask;
        }

        public override void ConnectionClosed(DbConnection connection, ConnectionEndEventData eventData) =>
            ClearOpenState(connection);

        public override Task ConnectionClosedAsync(DbConnection connection, ConnectionEndEventData eventData)
        {
            ClearOpenState(connection);
            return Task.CompletedTask;
        }

        private void ClearOpenState(DbConnection connection)
        {
            if (connection is SqlConnection sqlConn)
            {
                _pendingOpens.Remove(sqlConn);
                if (Trackers.TryGetValue(sqlConn, out var tracker))
                {
                    lock (tracker.SyncRoot)
                    {
                        tracker.GuardOpeningInProgress = false;
                        tracker.VerifiedClientConnectionId = Guid.Empty;
                    }
                }
            }
        }

        private static SqlConnection RequireSqlConnection(DbConnection connection) =>
            connection as SqlConnection
            ?? throw new InvalidOperationException("Fail-closed SQL guard: isolated EF Core context must use Microsoft.Data.SqlClient.SqlConnection.");
    }

    private sealed class IsolatedSqlCommandGuardInterceptor(Func<SqlIsolationSettings> settingsProvider) : DbCommandInterceptor
    {
        private void EnsureActiveConnectionVerified(DbCommand command)
        {
            if (command.Connection is not SqlConnection sqlConn)
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: refusing to execute SQL command on non-SqlConnection instance.");
            }

            var currentSettings = settingsProvider();
            if (!HasValidLiveSessionStamp(sqlConn, currentSettings, requireAppPrincipal: true))
            {
                throw new InvalidOperationException(
                    "Fail-closed SQL guard: refusing to execute SQL command because the active open SqlConnection lacks a valid live Docker/SQL session identity stamp for the current target.");
            }
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            EnsureActiveConnectionVerified(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            EnsureActiveConnectionVerified(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            EnsureActiveConnectionVerified(command);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            EnsureActiveConnectionVerified(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
        {
            EnsureActiveConnectionVerified(command);
            return result;
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            EnsureActiveConnectionVerified(command);
            return ValueTask.FromResult(result);
        }
    }

    private static async Task<string> RunDockerInspectAsync(string[] args, CancellationToken cancellationToken)
    {
        var psi = CreateDockerProcessStartInfo(args);
        Process? proc;
        try
        {
            proc = Process.Start(psi);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: unable to execute 'docker inspect' to verify external container identity.", ex);
        }

        if (proc is null)
        {
            throw new InvalidOperationException("Fail-closed SQL guard: failed to start 'docker inspect' process.");
        }

        using (proc)
        {
            var stdoutTask = proc.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = proc.StandardError.ReadToEndAsync(cancellationToken);
            await proc.WaitForExitAsync(cancellationToken);
            var stdout = await stdoutTask;
            _ = await stderrTask;

            if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: external Docker verification failed ('docker {string.Join(' ', args)}' exited with {proc.ExitCode}).");
            }

            return stdout;
        }
    }

    private static string RunDockerInspectSync(string[] args)
    {
        var psi = CreateDockerProcessStartInfo(args);
        Process? proc;
        try
        {
            proc = Process.Start(psi);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Fail-closed SQL guard: unable to execute 'docker inspect' to verify external container identity.", ex);
        }

        if (proc is null)
        {
            throw new InvalidOperationException("Fail-closed SQL guard: failed to start 'docker inspect' process.");
        }

        using (proc)
        {
            var stdoutTask = proc.StandardOutput.ReadToEndAsync();
            var stderrTask = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(15000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                throw new InvalidOperationException("Fail-closed SQL guard: 'docker inspect' timed out.");
            }

            var stdout = stdoutTask.GetAwaiter().GetResult();
            _ = stderrTask.GetAwaiter().GetResult();

            if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Fail-closed SQL guard: external Docker verification failed ('docker {string.Join(' ', args)}' exited with {proc.ExitCode}).");
            }

            return stdout;
        }
    }

    private static ProcessStartInfo CreateDockerProcessStartInfo(string[] args)
    {
        var psi = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        return psi;
    }
}

public sealed class SqlIsolationGuardOfflineTests
{
    private const string ValidSession = "8c7ea178-7ba2-44a3-85f1-ea12adfd3231";
    private const string ValidCloneMarker = "10bcb627-84f3-4409-8827-2277d5e710a4";

    [Theory]
    [InlineData(14334, ValidSession)]
    [InlineData(14335, ValidCloneMarker)]
    public void Sol001_Runtime_And_Catalog_Connections_Disable_Implicit_Session_Recovery(int port, string marker)
    {
        var input = $"Server=127.0.0.1,{port};Database=PetHotel;User Id=pethotel_app;Password=offline;Encrypt=False;Pooling=True";
        var runtime = SqlIsolationGuard.ValidateIsolatedEndpointOffline(input, "true", marker);
        var explicitMigrator = input.Replace("User Id=pethotel_app", "User Id=offline_migrator", StringComparison.Ordinal);
        var candidates = new[]
        {
            runtime.CanonicalConnectionString,
            SqlIsolationGuard.ValidateMigratorConnectionOffline(runtime.CanonicalConnectionString, explicitMigrator),
            SqlIsolationGuard.ValidateMigratorConnectionOffline(runtime.CanonicalConnectionString, null)
        };

        foreach (var candidate in candidates)
        {
            var options = new SqlConnectionStringBuilder(candidate);
            Assert.Equal(0, options.ConnectRetryCount);
            Assert.False(options.Pooling);
            Assert.Equal($"tcp:127.0.0.1,{port}", options.DataSource);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(255)]
    public void Sol001_Runtime_And_Migrator_Reject_Explicit_Recovery_Overrides(int retryCount)
    {
        const string runtime = "Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=offline;Encrypt=False";
        var unsafeInput = $"{runtime};ConnectRetryCount={retryCount}";
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateIsolatedEndpointOffline(unsafeInput, "true", ValidSession));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateMigratorConnectionOffline(runtime, unsafeInput));
    }

    private static string BuildDockerInspectJson(
        string id = "b194699db307ed4d97b60b65da5a89404f60ba506539a7f9df5142ab7cbb1f0a",
        string name = "/pethotel-dba001-test-sql",
        string status = "running",
        string health = "healthy",
        string hostname = "b194699db307",
        string image = SqlIsolationGuard.PinnedSqlImageDigest,
        string composeProject = "pethotel-dba001-test",
        string sessionLabel = ValidSession,
        string mountType = "volume",
        string volumeName = "pethotel-dba001-test_sql-data",
        string networkNamesCsv = "pethotel-dba001-test_network",
        string hostIp = "127.0.0.1",
        string hostPort = "14334")
    {
        var nets = string.Join(
            ",",
            networkNamesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(n => $"\"{n}\": {{}}"));

        return $$"""
            [
              {
                "Id": "{{id}}",
                "Name": "{{name}}",
                "State": { "Status": "{{status}}", "Health": { "Status": "{{health}}" } },
                "Config": {
                  "Hostname": "{{hostname}}",
                  "Image": "{{image}}",
                  "Labels": {
                    "com.docker.compose.project": "{{composeProject}}",
                    "pethotel.d2.session": "{{sessionLabel}}"
                  }
                },
                "Mounts": [
                  { "Type": "{{mountType}}", "Name": "{{volumeName}}", "Destination": "/var/opt/mssql" }
                ],
                "NetworkSettings": { "Networks": { {{nets}} } },
                "HostConfig": {
                  "PortBindings": {
                    "1433/tcp": [ { "HostIp": "{{hostIp}}", "HostPort": "{{hostPort}}" } ]
                  }
                }
              }
            ]
            """;
    }

    [Theory]
    // Unapproved ports (default 1433, OPS 14333, random 14330/14336/1434, missing port)
    [InlineData("Server=127.0.0.1,14333;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,1433;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14330;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14336;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,1434;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    // Host aliases, IPv6, wildcard IPs, named instances, protocol prefixes (np:, lpc:, admin:), container hostnames
    [InlineData("Server=localhost,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=.,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=(local),14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=::1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=0.0.0.0,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.1.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=host.docker.internal,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=pethotel-ops01-sql-1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=pethotel-dba001-test-sql,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1\\SQLEXPRESS,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=np:127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=lpc:127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=admin:127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    // SOL-DBA-003: Failover Partner & routing/transport/auth overrides on runtime connection string
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Failover Partner=127.0.0.1,14333", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Failover Partner=outside.example.com,1433", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Failover Partner=127.0.0.1,14335", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;MultiSubnetFailover=True", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;ApplicationIntent=ReadOnly", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Application Intent=ReadOnly", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Network Library=dbnmpntw", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;User Instance=True", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Authentication=Active Directory Password", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;ServerSPN=MSSQLSvc/ops:14333", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;HostNameInCertificate=ops.local", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False;Enclave Attestation Url=https://example.com", "true", ValidSession)]
    // Invalid flags, markers, principals, auth modes, databases
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "false", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "1", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", "not-a-guid")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False", "true", "00000000-0000-0000-0000-000000000000")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=other_user;Password=x;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;Integrated Security=True;Encrypt=False", "true", ValidSession)]
    [InlineData("Server=127.0.0.1,14334;Database=master;User Id=pethotel_app;Password=x;Encrypt=False", "true", ValidSession)]
    public void Guard_Fails_Closed_On_Host_Aliases_Unapproved_Ports_Routing_Overrides_Invalid_Markers_Flags_Or_Principals(
        string connectionString,
        string allowFlag,
        string marker)
    {
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateIsolatedEndpointOffline(connectionString, allowFlag, marker));
    }

    [Theory]
    [InlineData("Server=127.0.0.1,14335;Database=PetHotel;User Id=sa;Password=x;Encrypt=False")]
    [InlineData("Server=localhost,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False")]
    [InlineData("Server=127.0.0.1,14333;Database=PetHotel;User Id=sa;Password=x;Encrypt=False")]
    [InlineData("Server=127.0.0.1,14334;Database=master;User Id=sa;Password=x;Encrypt=False")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;Integrated Security=True;Encrypt=False")]
    // SOL-DBA-003: Failover Partner & routing/transport overrides on migrator connection string
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False;Failover Partner=127.0.0.1,14333")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False;Failover Partner=outside.example.com,1433")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False;MultiSubnetFailover=True")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False;ApplicationIntent=ReadOnly")]
    [InlineData("Server=127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False;Network Library=dbnmpntw")]
    [InlineData("Server=np:127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False")]
    [InlineData("Server=admin:127.0.0.1,14334;Database=PetHotel;User Id=sa;Password=x;Encrypt=False")]
    public void Guard_Fails_Closed_When_Migrator_Endpoint_Mismatches_Or_Uses_Routing_Overrides(string badMigratorConn)
    {
        const string validRuntime = "Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False";
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateMigratorConnectionOffline(validRuntime, badMigratorConn));
    }

    [Fact]
    public void Guard_Fails_Closed_On_Unverified_Or_Mismatched_External_Docker_Identity()
    {
        var marker = Guid.Parse(ValidSession);

        Assert.Throws<InvalidOperationException>(() => SqlIsolationGuard.ValidateDockerInspectPayload("", 14334, marker));
        Assert.Throws<InvalidOperationException>(() => SqlIsolationGuard.ValidateDockerInspectPayload("not-json", 14334, marker));
        Assert.Throws<InvalidOperationException>(() => SqlIsolationGuard.ValidateDockerInspectPayload("[]", 14334, marker));

        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(status: "exited"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(health: "unhealthy"), 14334, marker));

        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(name: "/pethotel-ops01-sql-1"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(composeProject: "pethotel-ops01"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(image: "mcr.microsoft.com/mssql/server:2022-latest"), 14334, marker));

        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(volumeName: "pethotel-ops01_sql-data"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(mountType: "bind"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(networkNamesCsv: "bridge"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(networkNamesCsv: "pethotel-dba001-test_network,pethotel-ops01_default"), 14334, marker));

        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(hostIp: "0.0.0.0"), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(hostPort: "14333"), 14334, marker));

        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(sessionLabel: ValidCloneMarker), 14334, marker));
        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(), 14334, marker, expectedContainerId: "deadbeefdeadbeef"));

        Assert.Throws<InvalidOperationException>(() =>
            SqlIsolationGuard.ValidateResourceSessionLabelPayload(
                """[{"Name":"pethotel-dba001-test_sql-data","Labels":{"pethotel.d2.session":"wrong"}}]""",
                "volume",
                "pethotel-dba001-test_sql-data",
                ValidSession));

        var verifiedSource = SqlIsolationGuard.ValidateDockerInspectPayload(BuildDockerInspectJson(), 14334, marker);
        Assert.Equal("b194699db307", verifiedSource.ContainerHostname);

        var cloneJson = BuildDockerInspectJson(
            name: "/pethotel-dba001-test-clone",
            volumeName: "pethotel-dba001-test_clone-data",
            networkNamesCsv: "pethotel-dba001-test_clone-network",
            hostPort: "14335");
        var verifiedClone = SqlIsolationGuard.ValidateDockerInspectPayload(
            cloneJson,
            14335,
            Guid.Parse(ValidCloneMarker),
            expectedDockerSession: ValidSession);
        Assert.Equal(14335, verifiedClone.HostPort);
    }

    [Fact]
    public void Guard_Accepts_Valid_Offline_Allowlisted_Endpoints_And_Normalizes_Pooling_False()
    {
        var src = SqlIsolationGuard.ValidateIsolatedEndpointOffline(
            "Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False",
            "true",
            ValidSession);
        Assert.Equal(14334, src.Port);
        var srcBuilder = new SqlConnectionStringBuilder(src.CanonicalConnectionString);
        Assert.False(srcBuilder.Pooling);
        Assert.Equal("tcp:127.0.0.1,14334", srcBuilder.DataSource);
        Assert.Equal(string.Empty, srcBuilder.FailoverPartner);

        var clone = SqlIsolationGuard.ValidateIsolatedEndpointOffline(
            "Server=tcp:127.0.0.1,14335;Database=PetHotel;User Id=pethotel_app;Password=x;Encrypt=False",
            "true",
            ValidCloneMarker);
        Assert.Equal(14335, clone.Port);
    }
}

[Collection("IsolatedSqlServer")]
public sealed class SqlIsolationGuardLiveTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Sol001_Killed_Idle_Sessions_Cannot_Recover_And_Write_Through_Ef_Di_Raw_Or_Catalog()
    {
        var settings = SqlIsolationSettings.FromEnvironment();
        var tag = $"SOL001_KILLED_{Guid.NewGuid():N}";
        await using var admin = await fixture.OpenCatalogConnectionAsync();
        await using var ef = await fixture.CreateAppDbContextAsync();
        await using var provider = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var di = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await di.Database.OpenConnectionAsync();
        await using var raw = await fixture.OpenAppConnectionAsync();
        await using var catalog = await fixture.OpenCatalogConnectionAsync();

        const string insertSql = """
            INSERT dbo.AuditLog (OccurredAtUtc, ActorType, ActionCode, EntityType, EntityId, Summary)
            VALUES (SYSUTCDATETIME(), N'SYSTEM', @tag, N'GuardProbe', N'killed', N'Must not execute after session loss');
            """;
        var paths = new (SqlConnection Connection, AppDbContext? Context, bool Runtime)[]
        {
            ((SqlConnection)ef.Database.GetDbConnection(), ef, true),
            ((SqlConnection)di.Database.GetDbConnection(), di, true),
            (raw, null, true),
            (catalog, null, false)
        };

        foreach (var path in paths)
        {
            Assert.Equal(0, new SqlConnectionStringBuilder(path.Connection.ConnectionString).ConnectRetryCount);
            Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp(path.Connection, settings, path.Runtime));
            var originalId = path.Connection.ClientConnectionId;
            await using var session = path.Connection.CreateCommand();
            session.CommandText = "SELECT @@SPID;";
            var spid = Convert.ToInt32(await session.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            Assert.InRange(spid, 1, 32767);
            await using (var kill = admin.CreateCommand())
            {
                // spid comes from the exact verified D2 connection; admin is independently guarded on the same target.
                kill.CommandText = $"KILL {spid.ToString(CultureInfo.InvariantCulture)};";
                await kill.ExecuteNonQueryAsync();
            }

            var error = await Record.ExceptionAsync(async () =>
            {
                if (path.Context is not null)
                {
                    await path.Context.Database.ExecuteSqlRawAsync(insertSql, new SqlParameter("@tag", tag));
                }
                else
                {
                    await using var command = path.Connection.CreateCommand();
                    command.CommandText = insertSql;
                    command.Parameters.AddWithValue("@tag", tag);
                    await command.ExecuteNonQueryAsync();
                }
            });

            Assert.NotNull(error);
            if (error is InvalidOperationException guardError)
            {
                Assert.Contains("Fail-closed SQL guard", guardError.Message, StringComparison.Ordinal);
            }
            else
            {
                Assert.IsType<SqlException>(error);
            }
            Assert.True(path.Connection.State != ConnectionState.Open || path.Connection.ClientConnectionId == originalId);
            Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(path.Connection, settings, path.Runtime));
        }

        await using var verify = await fixture.CreateAppDbContextAsync();
        Assert.False(await verify.AuditLogs.AsNoTracking().AnyAsync(x => x.ActionCode == tag));
        // Subsequent work succeeds only through a fresh, fully verified session.
        Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp((SqlConnection)verify.Database.GetDbConnection(), settings));
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Sol001_OpenConnections_Carry_Live_SameSession_Identity_Stamps_Across_EfCore_Di_And_RawSqlConnection()
    {
        var currentSettings = SqlIsolationSettings.FromEnvironment();

        await using var dbEf = await fixture.CreateAppDbContextAsync();
        var efConn = Assert.IsType<SqlConnection>(dbEf.Database.GetDbConnection());
        Assert.Equal(ConnectionState.Open, efConn.State);
        Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp(efConn, currentSettings));

        await using var sp = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = sp.CreateAsyncScope();
        var dbDi = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbDi.Database.OpenConnectionAsync();
        var diConn = Assert.IsType<SqlConnection>(dbDi.Database.GetDbConnection());
        Assert.Equal(ConnectionState.Open, diConn.State);
        Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp(diConn, currentSettings));

        await using var rawConn = await fixture.OpenAppConnectionAsync();
        Assert.Equal(ConnectionState.Open, rawConn.State);
        Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp(rawConn, currentSettings));

        // Pooling=False ensures distinct physical TCP sessions rather than unverified pooled reuse
        Assert.NotEqual(efConn.ClientConnectionId, diConn.ClientConnectionId);
        Assert.NotEqual(efConn.ClientConnectionId, rawConn.ClientConnectionId);
        Assert.NotEqual(diConn.ClientConnectionId, rawConn.ClientConnectionId);
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Sol001_PostVerify_Marker_Or_Container_Swap_With_Unchanged_ConnectionString_FailsClosed_With_Zero_Mutation()
    {
        var currentSettings = SqlIsolationSettings.FromEnvironment();
        var swappedFixture = new SqlFixture(() => currentSettings);
        var probePrefix = $"SOL001_SWAP_{Guid.NewGuid():N}"[..24].ToUpperInvariant();

        // 1. Initial verified open succeeds (proving there is no false positive before target drift)
        await using (var initialDb = await swappedFixture.CreateAppDbContextAsync())
        {
            Assert.Equal(1, await initialDb.BootstrapStates.AsNoTracking().CountAsync());
        }

        // 2. Keep RuntimeConnectionString byte-for-byte identical, but simulate post-verify DB marker swap AND container swap
        var driftedStates = new[]
        {
            currentSettings with { ExpectedMarkerId = "ffffffff-ffff-4fff-8fff-ffffffffffff" },
            currentSettings with { ExpectedContainerId = "0000000000000000000000000000000000000000000000000000000000000000" }
        };

        var idx = 0;
        foreach (var drifted in driftedStates)
        {
            idx++;
            currentSettings = drifted;

            // Path A: Direct EF Core factory fails closed on connection open before returning context
            await Assert.ThrowsAsync<InvalidOperationException>(() => swappedFixture.CreateAppDbContextAsync());

            // Path B: DI-resolved AppDbContext fails closed before SaveChangesAsync can send INSERT
            await using (var sp = await swappedFixture.BuildRuntimeServiceProviderAsync())
            await using (var scope = sp.CreateAsyncScope())
            {
                var dbDi = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                dbDi.AuditLogs.Add(new PetHotel.Infrastructure.Domain.AuditLog
                {
                    OccurredAtUtc = DateTime.UtcNow,
                    ActorType = "SYSTEM",
                    ActionCode = $"{probePrefix}_DI_{idx}",
                    EntityType = "GuardProbe",
                    EntityId = idx.ToString(CultureInfo.InvariantCulture),
                    Summary = "Must never be inserted after post-verify target swap"
                });

                await Assert.ThrowsAsync<InvalidOperationException>(() => dbDi.SaveChangesAsync());
            }

            // Path C: Raw SqlConnection factory fails closed before returning open connection
            await Assert.ThrowsAsync<InvalidOperationException>(() => swappedFixture.OpenAppConnectionAsync());
        }

        // 3. Prove ZERO mutation occurred on SQL Server
        await using var verifyDb = await fixture.CreateAppDbContextAsync();
        Assert.False(await verifyDb.AuditLogs.AsNoTracking().AnyAsync(a => a.ActionCode.StartsWith(probePrefix)));
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Sol001_Reconnect_Reopen_And_Unverified_PreOpened_Connections_FailClosed_Before_Mutation()
    {
        var mutableSettings = SqlIsolationSettings.FromEnvironment();
        var reopenFixture = new SqlFixture(() => mutableSettings);
        var probePrefix = $"SOL001_REOPEN_{Guid.NewGuid():N}"[..24].ToUpperInvariant();

        await using var dbEf = await reopenFixture.CreateAppDbContextAsync();
        await using var sp = await reopenFixture.BuildRuntimeServiceProviderAsync();
        await using var scope = sp.CreateAsyncScope();
        var dbDi = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbDi.Database.OpenConnectionAsync();
        await using var rawConn = await reopenFixture.OpenAppConnectionAsync();

        // Close all three previously verified connections; stamps must be immediately revoked
        var efConn = (SqlConnection)dbEf.Database.GetDbConnection();
        var diConn = (SqlConnection)dbDi.Database.GetDbConnection();
        await dbEf.Database.CloseConnectionAsync();
        await dbDi.Database.CloseConnectionAsync();
        await rawConn.CloseAsync();

        Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(efConn, mutableSettings));
        Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(diConn, mutableSettings));
        Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(rawConn, mutableSettings));

        // Simulate target marker drift occurring while connections are closed
        mutableSettings = mutableSettings with { ExpectedMarkerId = "eeeeeeee-eeee-4eee-8eee-eeeeeeeeeeee" };

        // Reopen via EF Core SaveChangesAsync -> blocked before INSERT
        dbEf.AuditLogs.Add(new PetHotel.Infrastructure.Domain.AuditLog
        {
            OccurredAtUtc = DateTime.UtcNow,
            ActorType = "SYSTEM",
            ActionCode = $"{probePrefix}_EF",
            EntityType = "GuardProbe",
            EntityId = "1",
            Summary = "Must never be inserted on unverified EF reopen"
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => dbEf.SaveChangesAsync());

        // Reopen via DI AppDbContext SaveChangesAsync -> blocked before INSERT
        dbDi.AuditLogs.Add(new PetHotel.Infrastructure.Domain.AuditLog
        {
            OccurredAtUtc = DateTime.UtcNow,
            ActorType = "SYSTEM",
            ActionCode = $"{probePrefix}_DI",
            EntityType = "GuardProbe",
            EntityId = "2",
            Summary = "Must never be inserted on unverified DI reopen"
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => dbDi.SaveChangesAsync());

        // Reopen on raw SqlConnection (both async and sync) -> StateChange guard revokes stamp & throws immediately
        await Assert.ThrowsAsync<InvalidOperationException>(() => rawConn.OpenAsync());
        Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(rawConn, mutableSettings));
        await rawConn.CloseAsync();
        Assert.Throws<InvalidOperationException>(() => rawConn.Open());
        Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(rawConn, mutableSettings));
        await rawConn.CloseAsync();

        // Pre-opened raw SqlConnection bypassing OpenVerifiedRuntimeConnectionAsync -> blocked by CommandGuardInterceptor before INSERT
        var baseSettings = SqlIsolationSettings.FromEnvironment();
        var (canonicalConn, basePort, baseMarker) = SqlIsolationGuard.ValidateIsolatedEndpointOffline(
            baseSettings.RuntimeConnectionString,
            baseSettings.AllowOptInFlag,
            baseSettings.ExpectedMarkerId);
        _ = await SqlIsolationGuard.VerifyExternalDockerTargetAsync(
            basePort,
            baseMarker,
            baseSettings.ExpectedContainerId,
            baseSettings.ExpectedDockerSession);

        await using (var unverifiedRaw = new SqlConnection(canonicalConn))
        {
            await unverifiedRaw.OpenAsync();
            Assert.False(SqlIsolationGuard.HasValidLiveSessionStamp(unverifiedRaw, baseSettings));

            var unverifiedOptions = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(unverifiedRaw)
                .AddInterceptors(SqlIsolationGuard.CreateEfCoreInterceptors(() => baseSettings))
                .Options;

            await using var unverifiedDb = new AppDbContext(unverifiedOptions);
            unverifiedDb.AuditLogs.Add(new PetHotel.Infrastructure.Domain.AuditLog
            {
                OccurredAtUtc = DateTime.UtcNow,
                ActorType = "SYSTEM",
                ActionCode = $"{probePrefix}_RAW",
                EntityType = "GuardProbe",
                EntityId = "3",
                Summary = "Must never execute command on unverified pre-opened SqlConnection"
            });

            var dbEx = await Assert.ThrowsAsync<DbUpdateException>(() => unverifiedDb.SaveChangesAsync());
            var guardEx = Assert.IsType<InvalidOperationException>(dbEx.InnerException);
            Assert.Contains("Fail-closed SQL guard", guardEx.Message, StringComparison.Ordinal);
        }

        // Prove ZERO mutation occurred across all reopen / unverified paths
        await using var verifyDb = await fixture.CreateAppDbContextAsync();
        Assert.False(await verifyDb.AuditLogs.AsNoTracking().AnyAsync(a => a.ActionCode.StartsWith(probePrefix)));
    }
}
