namespace PetHotel.Infrastructure.Application.Reviews;

public static class ReviewInvitationRules
{
    // One stage at most per run. Restart after several missed dates never sends a burst.
    public static int DueStage(DateTime eligible, DateTime now, int sentStage, bool stopped)
    {
        if (stopped || now < eligible || now >= eligible.AddDays(ReviewRules.SubmissionDays)) return 0;
        var due = now >= eligible.AddDays(ReviewRules.SubmissionDays - 2) ? 3 :
            now >= eligible.AddDays(3) ? 2 : 1;
        return due > sentStage ? due : 0;
    }
}
