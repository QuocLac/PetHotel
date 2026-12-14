namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class SchemaCatalogTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac002_SqlServer_Catalog_Views_Match_56_Tables_6_CompositePks_27_Vnd_8_Cascades_And_Zero_Shadow_Fks()
    {
        await using var conn = await fixture.OpenCatalogConnectionAsync();

        // 1. Exact 56 dbo user tables (excluding __EFMigrationsHistory)
        var tables = new List<string>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT t.name
                FROM sys.tables AS t
                INNER JOIN sys.schemas AS s ON t.schema_id = s.schema_id
                WHERE t.is_ms_shipped = 0
                  AND s.name = N'dbo'
                  AND t.name <> N'__EFMigrationsHistory'
                ORDER BY t.name;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        Assert.Equal(56, tables.Count);
        Assert.DoesNotContain("AspNetUserPasskeys", tables, StringComparer.OrdinalIgnoreCase);

        // 2. Exact 6 composite PRIMARY KEY constraints in SQL catalog
        var compositePkTables = new List<string>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT t.name
                FROM sys.key_constraints AS kc
                INNER JOIN sys.tables AS t ON kc.parent_object_id = t.object_id
                INNER JOIN sys.index_columns AS ic ON kc.parent_object_id = ic.object_id AND kc.unique_index_id = ic.index_id
                WHERE kc.type = 'PK' AND t.name <> N'__EFMigrationsHistory'
                GROUP BY t.name
                HAVING COUNT(*) > 1
                ORDER BY t.name;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                compositePkTables.Add(reader.GetString(0));
            }
        }

        Assert.Equal(
            ["AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens", "RoomNightOwnership", "RoomTypeAddon", "RoomTypeAmenity"],
            compositePkTables);

        // 3. Exact 27 decimal(18,0) VND columns across 14 tables & 2 decimal(5,2) RatePercent columns
        var vndColumns = new List<(string Table, string Column)>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT t.name, c.name
                FROM sys.columns AS c
                INNER JOIN sys.tables AS t ON c.object_id = t.object_id
                INNER JOIN sys.types AS ty ON c.user_type_id = ty.user_type_id
                WHERE t.is_ms_shipped = 0
                  AND ty.name = N'decimal'
                  AND c.precision = 18
                  AND c.scale = 0;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vndColumns.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        Assert.Equal(27, vndColumns.Count);
        Assert.Equal(14, vndColumns.Select(x => x.Table).Distinct(StringComparer.Ordinal).Count());

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT COUNT(*)
                FROM sys.columns AS c
                INNER JOIN sys.tables AS t ON c.object_id = t.object_id
                INNER JOIN sys.types AS ty ON c.user_type_id = ty.user_type_id
                WHERE t.is_ms_shipped = 0
                  AND c.name = N'RatePercent'
                  AND ty.name = N'decimal'
                  AND c.precision = 5
                  AND c.scale = 2;
                """;
            Assert.Equal(2, Convert.ToInt32(await cmd.ExecuteScalarAsync()));
        }

        // 4. Foreign keys: exact 8 ON DELETE CASCADE, all others ON DELETE NO ACTION, exact 38 referencing AspNetUsers, zero shadow FKs
        var fks = new List<(string Name, string Parent, string Referenced, byte DeleteAction)>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT fk.name, tp.name AS ParentTable, tr.name AS ReferencedTable, fk.delete_referential_action
                FROM sys.foreign_keys AS fk
                INNER JOIN sys.tables AS tp ON fk.parent_object_id = tp.object_id
                INNER JOIN sys.tables AS tr ON fk.referenced_object_id = tr.object_id;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                fks.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetByte(3)));
            }
        }

        Assert.Equal(8, fks.Count(x => x.DeleteAction == 1));
        Assert.All(fks.Where(x => x.DeleteAction != 1), x => Assert.Equal((byte)0, x.DeleteAction));
        Assert.Equal(38, fks.Count(x => x.Referenced == "AspNetUsers"));
        Assert.Contains(fks, x => x.Name == "FK_Booking_ResponsibleStaffUser" &&
            x.Parent == "Booking" && x.Referenced == "AspNetUsers" && x.DeleteAction == 0);
        Assert.Contains(fks, x => x.Name == "FK_BookingChargeLine_Supersedes_SameBooking");
        Assert.Contains(fks, x => x.Name == "FK_BookingChargeLine_PhysicalRoom");
        Assert.Contains(fks, x => x.Name == "FK_Night_Allocation");
        Assert.Contains(fks, x => x.Name == "FK_Night_Pet_Customer");
        Assert.Contains(fks, x => x.Name == "FK_Night_RoomNightOwner");

        // Zero unintended shadow columns ending in digits like PetId1, CustomerId1, BookingId1
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT COUNT(*)
                FROM sys.columns AS c
                INNER JOIN sys.tables AS t ON c.object_id = t.object_id
                WHERE t.is_ms_shipped = 0
                  AND (c.name LIKE N'%Id1' OR c.name LIKE N'%Id2');
                """;
            Assert.Equal(0, Convert.ToInt32(await cmd.ExecuteScalarAsync()));
        }

        // 5. Canonical AK / UK / IX / CHECK names on SQL Server
        var keyAndIndexNames = new HashSet<string>(StringComparer.Ordinal);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT i.name
                FROM sys.indexes AS i
                INNER JOIN sys.tables AS t ON i.object_id = t.object_id
                WHERE t.is_ms_shipped = 0 AND i.name IS NOT NULL;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                keyAndIndexNames.Add(reader.GetString(0));
            }
        }

        foreach (var expectedName in new[]
        {
            "PK_RoomNightOwnership",
            "AK_RoomNightOwnership_Owner",
            "IX_RoomNightOwnership_Customer_Date",
            "AK_RoomAllocation_NightKey",
            "UX_Night_RoomSlotDate",
            "UX_Night_PetDate",
            "UX_Night_AllocDate",
            "UX_BookingChargeLine_SingleActiveBasePerRoomNight",
            "UX_BookingChargeLine_SingleActiveRoomRatePerPetNight",
            "UX_BookingChargeLine_MutationKey",
            "UX_AspNetUsers_NormalizedEmail",
            "UX_AspNetUsers_NormalizedUserName",
            "UX_AspNetRoles_NormalizedName",
            "UX_AspNetUserRoles_SingleRole",
            "UX_PolicyFaqEntry_CodeVersion",
            "UX_PolicyFaqEntry_CurrentPerCode",
            "UX_PromotionRedemption_ActivePerBooking"
        })
        {
            Assert.Contains(expectedName, keyAndIndexNames);
        }

        // Verify Identity canonical unique indexes are non-filtered (has_filter = 0)
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT COUNT(*)
                FROM sys.indexes
                WHERE name IN (
                    N'UX_AspNetUsers_NormalizedEmail',
                    N'UX_AspNetUsers_NormalizedUserName',
                    N'UX_AspNetRoles_NormalizedName',
                    N'UX_AspNetUserRoles_SingleRole'
                )
                AND is_unique = 1
                AND has_filter = 0;
                """;
            Assert.Equal(4, Convert.ToInt32(await cmd.ExecuteScalarAsync()));
        }

        // 6. Verify canonical & C2-signed CHECK constraint names in SQL Server sys.check_constraints
        var sqlCheckNames = new HashSet<string>(StringComparer.Ordinal);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT cc.name
                FROM sys.check_constraints AS cc
                INNER JOIN sys.tables AS t ON cc.parent_object_id = t.object_id
                WHERE t.is_ms_shipped = 0;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                sqlCheckNames.Add(reader.GetString(0));
            }
        }

        foreach (var expectedCheck in new[]
        {
            "CK_AspNetRoles_SystemCatalog",
            "CK_HotelProfileSetting_Singleton",
            "CK_HotelProfileSetting_GeoBounds",
            "CK_PolicyFaqEntry_ContentType",
            "CK_PolicyFaqEntry_CurrentMustBePublished",
            "CK_UserConsent_PolicyCodeMatch",
            "CK_BookingChargeLine_RoomNightContract",
            "CK_RoomAllocation_StatusLifecycle",
            "CK_RoomAllocation_Slot",
            "CK_Night_InRange"
        })
        {
            Assert.Contains(expectedCheck, sqlCheckNames);
        }

        Assert.DoesNotContain("CK_AspNetRoles_SystemRoles", sqlCheckNames);
        Assert.DoesNotContain("CK_HotelProfileSetting_Coordinates", sqlCheckNames);
    }
}
