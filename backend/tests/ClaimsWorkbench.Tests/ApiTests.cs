using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimsWorkbench.Api.Contracts;
using ClaimsWorkbench.Api.Domain;
using ClaimsWorkbench.Api.Services;
using ClaimsWorkbench.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsWorkbench.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
    private readonly HttpClient _http = factory.CreateClient();

    private Task<T?> Read<T>(HttpResponseMessage r) => r.Content.ReadFromJsonAsync<T>(Json);

    private async Task<ClaimDetailDto> Get(int id) =>
        (await Read<ClaimDetailDto>(await _http.GetAsync($"/api/claims/{id}")))!;

    private async Task<int> FindClaim(ClaimStatus status)
    {
        var page = await Read<PagedResult<ClaimSummaryDto>>(await _http.GetAsync($"/api/claims?status={status}&pageSize=1"));
        return page!.Items.First().Id;
    }

    [Fact]
    public async Task Fnol_creates_new_unassigned_claim_and_records_intake_actor()
    {
        var policies = await Read<List<PolicyDto>>(await _http.GetAsync("/api/intake/policies"));
        var policy = Assert.IsType<PolicyDto>(policies!.FirstOrDefault());
        var lossDate = DateTime.UtcNow.Date.AddDays(-1);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/intake/claims")
        {
            Content = JsonContent.Create(new CreateFnolRequest(
                policy.Id, "Jamie Rivera", "jamie.rivera@example.test", "+1 555 0123",
                lossDate, "Vehicle damaged in a parking lot incident.")),
        };
        request.Headers.Add("X-Actor", "FNOL Intake Desk");

        var response = await _http.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var claim = await Read<ClaimDetailDto>(response);
        Assert.Equal(ClaimStatus.New, claim!.Summary.Status);
        Assert.Equal(lossDate, claim.Summary.LossDate);
        Assert.Null(claim.Summary.AdjusterId);
        Assert.Equal(policy.PolicyNumber, claim.Policy.PolicyNumber);
        Assert.Contains(claim.Events, e => e.Type == ClaimEventType.Created && e.Actor == "FNOL Intake Desk");

        var queue = await Read<PagedResult<ClaimSummaryDto>>(
            await _http.GetAsync($"/api/claims?status=New&q={claim.Summary.ClaimNumber}"));
        Assert.Contains(queue!.Items, item => item.Id == claim.Summary.Id);
    }

    [Fact]
    public async Task Fnol_rejects_a_loss_date_outside_the_policy_period()
    {
        var policies = await Read<List<PolicyDto>>(await _http.GetAsync("/api/intake/policies"));
        var policy = Assert.IsType<PolicyDto>(policies!.FirstOrDefault());
        var response = await _http.PostAsJsonAsync("/api/intake/claims", new CreateFnolRequest(
            policy.Id, "Jamie Rivera", "jamie.rivera@example.test", "+1 555 0123",
            policy.StartDate.Date.AddDays(-1), "Vehicle damaged in a parking lot incident."));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task List_filters_by_status_and_pages()
    {
        var page = await Read<PagedResult<ClaimSummaryDto>>(await _http.GetAsync("/api/claims?status=New&pageSize=2"));
        Assert.All(page!.Items, c => Assert.Equal(ClaimStatus.New, c.Status));
        Assert.True(page.Total >= 2);
    }

    [Fact]
    public async Task List_search_matches_claimant_name()
    {
        var page = await Read<PagedResult<ClaimSummaryDto>>(await _http.GetAsync("/api/claims?q=gomez"));
        Assert.Single(page!.Items);
        Assert.Equal("Alicia Gomez", page.Items[0].ClaimantName);
    }

    [Fact]
    public async Task Unknown_claim_returns_404_problem_details()
    {
        var r = await _http.GetAsync("/api/claims/99999");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        var p = await Read<JsonElement>(r);
        Assert.Equal(404, p.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Status_change_updates_claim_bumps_version_and_logs_event()
    {
        var id = await FindClaim(ClaimStatus.New);
        var before = await Get(id);
        var r = await _http.PostAsJsonAsync($"/api/claims/{id}/status",
            new ChangeStatusRequest(ClaimStatus.Triage, before.Summary.Version, null));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var after = await Read<ClaimDetailDto>(r);
        Assert.Equal(ClaimStatus.Triage, after!.Summary.Status);
        Assert.Equal(before.Summary.Version + 1, after.Summary.Version);
        Assert.Contains(after.Events, e => e.Type == ClaimEventType.StatusChanged && e.Summary.Contains("Triage"));
    }

    [Fact]
    public async Task Stale_version_returns_409_and_changes_nothing()
    {
        var id = await FindClaim(ClaimStatus.Triage);
        var before = await Get(id);
        var r = await _http.PostAsJsonAsync($"/api/claims/{id}/status",
            new ChangeStatusRequest(ClaimStatus.Investigating, before.Summary.Version - 1, null));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var p = await Read<JsonElement>(r);
        Assert.Equal(before.Summary.Version, p.GetProperty("currentVersion").GetInt32());
        Assert.Equal(ClaimStatus.Triage, (await Get(id)).Summary.Status);
    }

    [Fact]
    public async Task Invalid_transition_returns_422()
    {
        var id = await FindClaim(ClaimStatus.Investigating);
        var v = (await Get(id)).Summary.Version;
        var r = await _http.PostAsJsonAsync($"/api/claims/{id}/status", new ChangeStatusRequest(ClaimStatus.Closed, v, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
    }

    [Fact]
    public async Task Reserve_cannot_exceed_policy_limit_or_drop_below_paid()
    {
        var id = await FindClaim(ClaimStatus.Approved);
        var d = await Get(id);
        var tooHigh = await _http.PostAsJsonAsync($"/api/claims/{id}/reserve",
            new SetReserveRequest(d.Policy.CoverageLimit + 1, d.Summary.Version, "test"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooHigh.StatusCode);
        var tooLow = await _http.PostAsJsonAsync($"/api/claims/{id}/reserve",
            new SetReserveRequest(d.Summary.Paid - 1, d.Summary.Version, "test"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLow.StatusCode);
    }

    [Fact]
    public async Task Payment_reduces_outstanding_exposure_and_cannot_exceed_reserve()
    {
        var id = await FindClaim(ClaimStatus.Approved);
        var d = await Get(id);
        var r = await _http.PostAsJsonAsync($"/api/claims/{id}/payments",
            new RecordPaymentRequest(100, d.Summary.Version, "partial"));
        var after = await Read<ClaimDetailDto>(r);
        Assert.Equal(d.Summary.Outstanding - 100, after!.Summary.Outstanding);

        var over = await _http.PostAsJsonAsync($"/api/claims/{id}/payments",
            new RecordPaymentRequest(after.Summary.Outstanding + 1, after.Summary.Version, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
    }

    [Fact]
    public async Task Closing_a_settled_claim_releases_unused_reserve()
    {
        var id = await FindClaim(ClaimStatus.Settled);
        var d = await Get(id);
        // seed data has paid == reserve; create headroom first
        var withReserve = await Read<ClaimDetailDto>(await _http.PostAsJsonAsync($"/api/claims/{id}/reserve",
            new SetReserveRequest(d.Summary.Reserve + 500, d.Summary.Version, "Extra cover")));
        var closed = await Read<ClaimDetailDto>(await _http.PostAsJsonAsync($"/api/claims/{id}/status",
            new ChangeStatusRequest(ClaimStatus.Closed, withReserve!.Summary.Version, null)));
        Assert.Equal(0, closed!.Summary.Outstanding);
    }

    [Fact]
    public async Task Summary_exposure_equals_reserve_minus_paid_of_open_claims()
    {
        var s = await Read<WorkbenchSummaryDto>(await _http.GetAsync("/api/workbench/summary"));
        Assert.Equal(s!.TotalReserve - s.TotalPaid, s.OutstandingExposure);
        Assert.True(s.OpenClaims > 0);
    }

    [Fact]
    public async Task Document_upload_rejects_bad_types_and_accepts_valid_files()
    {
        var id = await FindClaim(ClaimStatus.Investigating);
        MultipartFormDataContent Form(string name, byte[] bytes)
        {
            var f = new MultipartFormDataContent { { new StringContent("Photo"), "category" } };
            f.Add(new ByteArrayContent(bytes), "file", name);
            return f;
        }

        var bad = await _http.PostAsync($"/api/claims/{id}/documents", Form("virus.exe", [1, 2, 3]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);

        var ok = await _http.PostAsync($"/api/claims/{id}/documents", Form("damage.png", [1, 2, 3, 4]));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var detail = await Read<ClaimDetailDto>(ok);
        var doc = Assert.Single(detail!.Documents, x => x.FileName == "damage.png");

        var dl = await _http.GetAsync($"/api/claims/{id}/documents/{doc.Id}/content");
        Assert.Equal([1, 2, 3, 4], await dl.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Message_is_queued_then_delivered_by_outbox()
    {
        var id = await FindClaim(ClaimStatus.Investigating);
        var repairer = (await Read<List<RepairerDto>>(await _http.GetAsync("/api/repairers")))![0];
        var queued = await Read<ClaimDetailDto>(await _http.PostAsJsonAsync($"/api/claims/{id}/messages",
            new SendMessageRequest(repairer.Id, "Please send the estimate")));
        Assert.Equal(MessageStatus.Pending, queued!.Messages[0].Status);

        await RunOutbox();
        Assert.Equal(MessageStatus.Sent, (await Get(id)).Messages[0].Status);
    }

    [Fact]
    public async Task Failing_delivery_is_retried_then_marked_failed()
    {
        var id = await FindClaim(ClaimStatus.Approved);
        var repairer = (await Read<List<RepairerDto>>(await _http.GetAsync("/api/repairers")))![0];
        await _http.PostAsJsonAsync($"/api/claims/{id}/messages", new SendMessageRequest(repairer.Id, "boom [fail]"));

        for (var i = 0; i < OutboxProcessor.MaxAttempts; i++)
        {
            await RunOutbox();
            await factory.WithDbAsync(async db =>
            {   // skip the back-off wait
                foreach (var m in db.Messages.Where(m => m.Status == MessageStatus.Pending)) m.NextAttemptAt = DateTime.UtcNow.AddMinutes(-1);
                return await db.SaveChangesAsync();
            });
        }
        var msg = (await Get(id)).Messages.First(m => m.Body.Contains("[fail]"));
        Assert.Equal(MessageStatus.Failed, msg.Status);
        Assert.Equal(OutboxProcessor.MaxAttempts, msg.Attempts);
    }

    private async Task RunOutbox()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(CancellationToken.None);
    }
}
