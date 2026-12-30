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
            new Repairer { Name = "Northstar Collision Center", Email = "intake@northstar.example.test", City = "Chicago" },
            new Repairer { Name = "Pioneer Auto & Glass", Email = "claims@pioneer.example.test", City = "Austin" },
            new Repairer { Name = "Summit Property Restoration", Email = "desk@summit.example.test", City = "Denver" },
        };
        db.Adjusters.AddRange(adjusters);
        db.Repairers.AddRange(repairers);

        var policySeeds = new[]
        {
            new SeedPolicy("AUTO-CA-48372015", ClaimType.Motor, "US-CA", 100000, 500, 24, 8),
            new SeedPolicy("AUTO-WA-20518473", ClaimType.Motor, "US-WA", 150000, 750, 18, 6),
            new SeedPolicy("HOME-IL-91734062", ClaimType.Property, "US-IL", 425000, 1500, 30, 10),
            new SeedPolicy("AUTO-TX-64192835", ClaimType.Motor, "US-TX", 100000, 1000, 22, 7),
            new SeedPolicy("HOME-CO-75310946", ClaimType.Property, "US-CO", 560000, 2500, 20, 9),
            new SeedPolicy("AUTO-NJ-18462750", ClaimType.Motor, "US-NJ", 200000, 500, 16, 5),
            new SeedPolicy("HOME-OR-32805194", ClaimType.Property, "US-OR", 390000, 1000, 28, 8),
            new SeedPolicy("AUTO-AZ-48271603", ClaimType.Motor, "US-AZ", 125000, 750, 14, 11),
            new SeedPolicy("HOME-NY-57280416", ClaimType.Property, "US-NY", 680000, 2500, 26, 4),
            new SeedPolicy("AUTO-FL-86034127", ClaimType.Motor, "US-FL", 100000, 1000, 12, 3),
            new SeedPolicy("HOME-VA-16093752", ClaimType.Property, "US-VA", 475000, 1500, 19, 7),
            new SeedPolicy("AUTO-OH-72945081", ClaimType.Motor, "US-OH", 150000, 500, 25, 6),
        };
        var policies = policySeeds.ToDictionary(
            seed => seed.Number,
            seed => new Policy
            {
                PolicyNumber = seed.Number,
                Market = seed.Market,
                CoverType = seed.CoverType,
                CoverageLimit = seed.CoverageLimit,
                Excess = seed.Excess,
                StartDate = now.AddMonths(-seed.MonthsInForce),
                EndDate = now.AddMonths(seed.MonthsUntilRenewal),
            });
        db.Policies.AddRange(policies.Values);

        var claims = new[]
        {
            new SeedClaim("CW-26001", "Alicia Gomez", "AUTO-CA-48372015", ClaimStatus.New, Priority.High,
                "Rear-end collision at a signalized intersection; rear bumper and boot damage reported.", 0, 0, 7, 7, null, null),
            new SeedClaim("CW-26002", "Noah Chen", "AUTO-WA-20518473", ClaimStatus.New, Priority.Medium,
                "Low-speed parking-lot collision. The claimant reports damage to the passenger-side doors.", 0, 0, 2, 2, null, null),
            new SeedClaim("CW-26003", "Priya Shah", "HOME-IL-91734062", ClaimStatus.New, Priority.Low,
                "Water staining appeared on the kitchen ceiling after a supply-line leak upstairs.", 0, 0, 0, 0, null, null),
            new SeedClaim("CW-26004", "Marcus Lee", "AUTO-TX-64192835", ClaimStatus.Triage, Priority.High,
                "Two-vehicle collision during heavy rain. Both drivers reported neck discomfort.", 0, 0, 11, 2, 1, 0),
            new SeedClaim("CW-26005", "Emma Wilson", "HOME-CO-75310946", ClaimStatus.Triage, Priority.Medium,
                "Hail damaged roof shingles and two skylights; contractor inspection requested.", 0, 0, 4, 1, 2, 2),
            new SeedClaim("CW-26006", "Olivia Brown", "AUTO-NJ-18462750", ClaimStatus.Investigating, Priority.High,
                "Vehicle struck a guardrail. Police report and repair estimate are being reviewed.", 22000, 0, 16, 3, 0, 0),
            new SeedClaim("CW-26007", "Liam Davis", "HOME-OR-32805194", ClaimStatus.Investigating, Priority.Medium,
                "A storm-damaged tree affected the detached garage roof and exterior siding.", 14000, 0, 9, 2, 1, 2),
            new SeedClaim("CW-26008", "Sophia Patel", "AUTO-AZ-48271603", ClaimStatus.Approved, Priority.High,
                "Covered side-impact collision. Repair estimate approved; supplemental estimate pending.", 12000, 2500, 24, 4, 0, 0),
            new SeedClaim("CW-26009", "Ethan Miller", "HOME-NY-57280416", ClaimStatus.Approved, Priority.Medium,
                "Dishwasher leak damaged lower cabinets and flooring; mitigation invoice received.", 8500, 1500, 5, 1, 2, 2),
            new SeedClaim("CW-26010", "Ava Johnson", "AUTO-FL-86034127", ClaimStatus.Approved, Priority.Low,
                "Windshield and hood damage from road debris. Final repair appointment is being arranged.", 10000, 0, 3, 0, 1, 1),
            new SeedClaim("CW-26011", "Noah Chen", "AUTO-WA-20518473", ClaimStatus.Settled, Priority.Medium,
                "Prior covered collision; agreed repair payment has been issued and confirmed.", 6000, 6000, 180, 90, 0, 0),
            new SeedClaim("CW-26012", "Mason Anderson", "HOME-VA-16093752", ClaimStatus.Settled, Priority.High,
                "Frozen pipe caused water damage to a utility room. Repairs and final payment are complete.", 4200, 4200, 19, 3, 2, 2),
            new SeedClaim("CW-26013", "Priya Shah", "HOME-IL-91734062", ClaimStatus.Closed, Priority.Low,
                "Earlier appliance-related water loss; repairs were completed and the file was closed.", 3000, 3000, 400, 380, 1, 2),
            new SeedClaim("CW-26014", "Lucas Martin", "AUTO-OH-72945081", ClaimStatus.Rejected, Priority.Low,
                "Reported damage was outside the covered loss period; denial explanation was sent.", 0, 0, 21, 18, 0, 1),
        };

        var claimants = new Dictionary<string, Claimant>(StringComparer.Ordinal);
        foreach (var seed in claims)
        {
            var reported = now.AddDays(-seed.DaysAgo);
            var updated = now.AddDays(-seed.LastActivityDaysAgo);
            if (!claimants.TryGetValue(seed.ClaimantName, out var claimant))
            {
                var contactNumber = claimants.Count + 1;
                claimant = new Claimant
                {
                    FullName = seed.ClaimantName,
                    Email = $"{seed.ClaimantName.ToLowerInvariant().Replace(' ', '.')}@example.test",
                    Phone = $"+1-202-555-01{contactNumber:D2}",
                };
                claimants.Add(seed.ClaimantName, claimant);
            }

            var policy = policies[seed.PolicyNumber];
            var adjuster = seed.AdjusterIndex is { } adjusterIndex ? adjusters[adjusterIndex] : null;
            var events = new List<ClaimEvent>
            {
                new()
                {
                    Type = ClaimEventType.Created,
                    Summary = "First notice of loss received",
                    Actor = "FNOL Intake Desk",
                    OccurredAt = reported,
                },
            };
            if (seed.Status != ClaimStatus.New)
            {
                events.Add(new ClaimEvent
                {
                    Type = ClaimEventType.StatusChanged,
                    Summary = $"Claim moved to {seed.Status} after review",
                    Actor = adjuster!.Name,
                    OccurredAt = updated,
                });
            }
            if (seed.Reserve > 0)
            {
                events.Add(new ClaimEvent
                {
                    Type = ClaimEventType.ReserveChanged,
                    Summary = $"Current reserve set to {seed.Reserve:N2}",
                    Actor = adjuster!.Name,
                    OccurredAt = updated,
                });
            }
            if (seed.Paid > 0)
            {
                events.Add(new ClaimEvent
                {
                    Type = ClaimEventType.PaymentRecorded,
                    Summary = $"Payment of {seed.Paid:N2} recorded",
                    Actor = adjuster!.Name,
                    OccurredAt = updated,
                });
            }

            db.Claims.Add(new Claim
            {
                ClaimNumber = seed.Number,
                Type = policy.CoverType,
                Status = seed.Status,
                Priority = seed.Priority,
                Description = seed.Description,
                LossDate = reported.AddDays(-2),
                ReportedDate = reported,
                UpdatedAt = updated,
                Claimant = claimant,
                Policy = policy,
                Adjuster = adjuster,
                Repairer = seed.RepairerIndex is { } repairerIndex ? repairers[repairerIndex] : null,
                Reserve = seed.Reserve,
                Paid = seed.Paid,
                Events = events,
            });
        }

        db.SaveChanges();
    }

    private sealed record SeedClaim(
        string Number,
        string ClaimantName,
        string PolicyNumber,
        ClaimStatus Status,
        Priority Priority,
        string Description,
        decimal Reserve,
        decimal Paid,
        int DaysAgo,
        int LastActivityDaysAgo,
        int? AdjusterIndex,
        int? RepairerIndex);

    private sealed record SeedPolicy(
        string Number,
        ClaimType CoverType,
        string Market,
        decimal CoverageLimit,
        decimal Excess,
        int MonthsInForce,
        int MonthsUntilRenewal);
}
