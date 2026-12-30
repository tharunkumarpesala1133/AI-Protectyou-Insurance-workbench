using ClaimsWorkbench.Api.Domain;

namespace ClaimsWorkbench.Api.Data;

public static class Seeder
{
    public static void Seed(WorkbenchDb db, DateTime now)
    {
        if (db.Claims.Any())
            return;

        var adjusters = new[]
        {
            new Adjuster { Name = "Alex Morgan", Email = "alex.morgan@example.test" },
            new Adjuster { Name = "Jordan Kim", Email = "jordan.kim@example.test" },
            new Adjuster { Name = "Sam Taylor", Email = "sam.taylor@example.test" },
        };
        var repairers = new[]
        {
            new Repairer { Name = "Northstar Auto", Email = "intake@northstar.example.test", City = "Chicago" },
            new Repairer { Name = "Pioneer Repairs", Email = "claims@pioneer.example.test", City = "Austin" },
            new Repairer { Name = "HomeSure Restoration", Email = "desk@homesure.example.test", City = "Denver" },
        };
        db.Adjusters.AddRange(adjusters);
        db.Repairers.AddRange(repairers);

        var claims = new[]
        {
            new SeedClaim("CW-26001", "Alicia Gomez", ClaimType.Motor, ClaimStatus.New, Priority.High, 0, 0, 7, 0, 0),
            new SeedClaim("CW-26002", "Noah Chen", ClaimType.Motor, ClaimStatus.New, Priority.Medium, 0, 0, 2, 1, 1),
            new SeedClaim("CW-26003", "Priya Shah", ClaimType.Property, ClaimStatus.New, Priority.Low, 0, 0, 0, 0, 2),
            new SeedClaim("CW-26004", "Marcus Lee", ClaimType.Motor, ClaimStatus.Triage, Priority.High, 0, 0, 11, 1, 0),
            new SeedClaim("CW-26005", "Emma Wilson", ClaimType.Property, ClaimStatus.Triage, Priority.Medium, 0, 0, 4, 2, 2),
            new SeedClaim("CW-26006", "Olivia Brown", ClaimType.Motor, ClaimStatus.Investigating, Priority.High, 22000, 0, 16, 0, 0),
            new SeedClaim("CW-26007", "Liam Davis", ClaimType.Property, ClaimStatus.Investigating, Priority.Medium, 14000, 0, 9, 1, 2),
            new SeedClaim("CW-26008", "Sophia Patel", ClaimType.Motor, ClaimStatus.Approved, Priority.High, 12000, 2500, 24, 0, 0),
            new SeedClaim("CW-26009", "Ethan Miller", ClaimType.Property, ClaimStatus.Approved, Priority.Medium, 8500, 1500, 5, 2, 2),
            new SeedClaim("CW-26010", "Ava Johnson", ClaimType.Motor, ClaimStatus.Approved, Priority.Low, 10000, 0, 3, 1, 1),
            new SeedClaim("CW-26011", "Isabella Garcia", ClaimType.Motor, ClaimStatus.Settled, Priority.Medium, 6000, 6000, 32, 0, 0),
            new SeedClaim("CW-26012", "Mason Anderson", ClaimType.Property, ClaimStatus.Settled, Priority.High, 4200, 4200, 19, 2, 2),
            new SeedClaim("CW-26013", "Mia Thomas", ClaimType.Property, ClaimStatus.Closed, Priority.Low, 3000, 3000, 45, 1, 2),
            new SeedClaim("CW-26014", "Lucas Martin", ClaimType.Motor, ClaimStatus.Rejected, Priority.Low, 0, 0, 21, 0, 1),
        };

        foreach (var seed in claims)
        {
            var reported = now.AddDays(-seed.DaysAgo);
            var claimant = new Claimant
            {
                FullName = seed.ClaimantName,
                Email = $"{seed.ClaimantName.ToLowerInvariant().Replace(' ', '.')}@example.test",
                Phone = "+1 555 0100",
            };
            var policy = new Policy
            {
                PolicyNumber = $"POL-{seed.Number[3..]}",
                Market = "US",
                CoverType = seed.Type,
                CoverageLimit = seed.Type == ClaimType.Motor ? 50000 : 100000,
                Excess = seed.Type == ClaimType.Motor ? 500 : 1000,
                StartDate = now.AddYears(-1),
                EndDate = now.AddYears(1),
            };
            db.Claims.Add(new Claim
            {
                ClaimNumber = seed.Number,
                Type = seed.Type,
                Status = seed.Status,
                Priority = seed.Priority,
                Description = $"{seed.Type} claim reported by {seed.ClaimantName}.",
                LossDate = reported.AddDays(-2),
                ReportedDate = reported,
                UpdatedAt = reported,
                Claimant = claimant,
                Policy = policy,
                Adjuster = adjusters[seed.AdjusterIndex],
                Repairer = repairers[seed.RepairerIndex],
                Reserve = seed.Reserve,
                Paid = seed.Paid,
                Events =
                [
                    new ClaimEvent
                    {
                        Type = ClaimEventType.Created,
                        Summary = $"Claim created in {seed.Status} status",
                        Actor = "System",
                        OccurredAt = reported,
                    },
                ],
            });
        }

        db.SaveChanges();
    }

    private sealed record SeedClaim(
        string Number,
        string ClaimantName,
        ClaimType Type,
        ClaimStatus Status,
        Priority Priority,
        decimal Reserve,
        decimal Paid,
        int DaysAgo,
        int AdjusterIndex,
        int RepairerIndex);
}
