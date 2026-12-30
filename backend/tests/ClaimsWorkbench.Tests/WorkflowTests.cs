using ClaimsWorkbench.Api.Domain;

namespace ClaimsWorkbench.Tests;

public class WorkflowTests
{
    private static Claim Make(ClaimStatus s, decimal reserve = 0, decimal paid = 0) =>
        new() { Status = s, Reserve = reserve, Paid = paid };

    [Theory]
    [InlineData(ClaimStatus.New, ClaimStatus.Triage)]
    [InlineData(ClaimStatus.Triage, ClaimStatus.Investigating)]
    [InlineData(ClaimStatus.Settled, ClaimStatus.Closed)]
    public void Allowed_transitions_pass(ClaimStatus from, ClaimStatus to) =>
        ClaimWorkflow.ValidateTransition(Make(from, 100, 10), to, null);

    [Theory]
    [InlineData(ClaimStatus.New, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.Settled)]
    [InlineData(ClaimStatus.Investigating, ClaimStatus.Closed)]
    public void Skipping_steps_is_rejected(ClaimStatus from, ClaimStatus to) =>
        Assert.Throws<RuleViolationException>(() => ClaimWorkflow.ValidateTransition(Make(from, 100, 10), to, null));

    [Fact]
    public void Approval_needs_a_reserve() =>
        Assert.Throws<RuleViolationException>(() =>
            ClaimWorkflow.ValidateTransition(Make(ClaimStatus.Investigating, 0), ClaimStatus.Approved, null));

    [Fact]
    public void Settlement_needs_a_payment() =>
        Assert.Throws<RuleViolationException>(() =>
            ClaimWorkflow.ValidateTransition(Make(ClaimStatus.Approved, 100, 0), ClaimStatus.Settled, null));

    [Theory]
    [InlineData(ClaimStatus.Triage, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.Investigating)]
    public void Reject_and_reopen_need_a_reason(ClaimStatus from, ClaimStatus to)
    {
        Assert.Throws<RuleViolationException>(() => ClaimWorkflow.ValidateTransition(Make(from, 100), to, "  "));
        ClaimWorkflow.ValidateTransition(Make(from, 100), to, "Customer supplied new evidence");
    }

    [Fact]
    public void Overdue_function_matches_sql_expression()
    {
        var now = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var expr = ClaimWorkflow.OverdueExpr(now).Compile();
        foreach (var status in Enum.GetValues<ClaimStatus>())
            foreach (var days in new[] { 0, 1, 3, 6, 8, 30 })
            {
                var c = new Claim { Status = status, ReportedDate = now.AddDays(-days), UpdatedAt = now.AddDays(-days) };
                Assert.Equal(expr(c), ClaimWorkflow.IsOverdue(c, now));
            }
    }
}
