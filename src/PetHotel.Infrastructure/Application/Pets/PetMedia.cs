namespace PetHotel.Infrastructure.Application.Pets;

public sealed record PetPhotoData(Guid Id, string? Caption, DateTime CreatedAtUtc, bool IsAvatar);
public sealed record PetPhotoPage(IReadOnlyList<PetPhotoData> Items, int Total, int Page, string Version)
{
    public const int PageSize = 8;
    public int Pages => Math.Max(1, (Total + PageSize - 1) / PageSize);
}
public sealed record PetPhotoUpload(Stream Input, string FileName, string ContentType);
public sealed record ProcessedPetPhoto(byte[] Image, byte[] Thumbnail);
public interface IPetImageProcessor { Task<ProcessedPetPhoto> Process(PetPhotoUpload file, CancellationToken ct); }
public interface IPetMediaStore
{
    Task<string> Write(ProcessedPetPhoto photo, CancellationToken ct);
    Task<byte[]?> Read(string reference, bool thumbnail, CancellationToken ct);
    Task Delete(string reference, CancellationToken ct);
}
public interface IPetMediaService
{
    Task<PetResult<PetPhotoPage>> List(PetActor actor, Guid petId, int page = 1, CancellationToken ct = default);
    Task<PetResult<byte[]>> Image(PetActor actor, Guid petId, Guid photoId, bool thumbnail, CancellationToken ct = default);
    Task<PetResult<bool>> Upload(PetActor actor, Guid petId, string version, IReadOnlyList<PetPhotoUpload> files, string? caption, bool avatar, CancellationToken ct = default);
    Task<PetResult<bool>> SelectAvatar(PetActor actor, Guid petId, Guid? photoId, string version, CancellationToken ct = default);
    Task<PetResult<bool>> Remove(PetActor actor, Guid petId, Guid photoId, string version, CancellationToken ct = default);
}
public interface IAssignedPetPortraitReader
{
    Task<PetResult<byte[]>> Portrait(PetActor actor, Guid petId, WorkLink work, CancellationToken ct = default);
}

public static class PetMediaRules
{
    public const int MaxPhotos = 200, MaxFiles = 5;
    public static bool ValidCaption(string? caption) => caption is null || caption.Length <= 500 && !caption.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'));
}
