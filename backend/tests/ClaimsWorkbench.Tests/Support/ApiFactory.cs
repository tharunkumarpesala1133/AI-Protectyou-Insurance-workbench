using ClaimsWorkbench.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsWorkbench.Tests.Support;

/// <summary>Boots the real API against a throwaway SQLite file and upload folder.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cw-tests-" + Guid.NewGuid().ToString("N"));

    public ApiFactory()
    {
        Directory.CreateDirectory(_dir);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_dir, "t.db")}");
        builder.UseSetting("Storage:Root", Path.Combine(_dir, "uploads"));
        builder.UseSetting("Outbox:Enabled", "false"); // tests drive the processor explicitly
    }

    public async Task<T> WithDbAsync<T>(Func<WorkbenchDb, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<WorkbenchDb>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }
}
