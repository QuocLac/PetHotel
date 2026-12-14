namespace PetHotel.Infrastructure.Application.Grooming;

public enum GroomingAction
{
    Assign, RequestMove, DeclineMove, Cancel, Reject, NoShow, CheckIn, Start, Progress,
    Done, Omit, Propose, Approve, Decline, Ready, Interrupt, HandOver, ReconcileHotel, ReassignAfterIntake
}

public sealed record GroomingCommand(GroomingAction Action, string? Note, Guid? StaffId, DateTime? LocalStart,
    decimal? Weight, bool Safe, Guid? ItemId, Guid? ReplacesLineId);
