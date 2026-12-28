namespace Legacy.Domain
{
    public class ClaimHandler
    {
        public Legacy.Modules.Submissions.Infrastructure.SubmissionDbContext? Db { get; set; }
    }
}

namespace Legacy.Modules.Submissions.Infrastructure
{
    public class SubmissionDbContext;
}
