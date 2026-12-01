using HeimevernetInnlevering1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Data;

/// <summary>Et lite sett demodata slik at hver rolle har noe å jobbe med. Kjøres én gang (se <see cref="Marker"/>).</summary>
public static class DemoDataSeeder
{
    public const AuditAction Marker = AuditAction.DemoDataCreated;

    /// <summary>Gir hendelsene prioritet og kartposisjon, og legger til to eksempler (planlagt og avsluttet). Kan kjøres flere ganger.</summary>
    private static async Task EnsureIncidentExamplesAsync(AppDbContext db, int leader)
    {
        var now = DateTime.UtcNow;
        var flom = await db.Hendelser.FirstOrDefaultAsync(h => h.Navn == "Flom i Glomma");
        if (flom is not null && flom.Breddegrad is null)
        {
            flom.Område = "Innlandet"; flom.Breddegrad = 60.7945m; flom.Lengdegrad = 11.0680m;
            flom.Prioritet =             IncidentPriority.High;
        }
        if (!await db.Hendelser.AnyAsync(h => h.Navn == "Kraftig nedbør – Hamarområdet"))
            db.Hendelser.Add(new Hendelse
            {
                OpprettetAvID = leader, Navn = "Kraftig nedbør – Hamarområdet", Område = "Hamar",
                Beskrivelse = "Varsel om kraftig nedbør. Beredskapen forberedes.", Starttidspunkt = now.AddDays(1),
                Status = IncidentStatus.Planned, Prioritet = IncidentPriority.Medium,
                Breddegrad = 60.7945m, Lengdegrad = 11.0680m
            });
        if (!await db.Hendelser.AnyAsync(h => h.Navn == "Skogbrann i Lærdal"))
            db.Hendelser.Add(new Hendelse
            {
                OpprettetAvID = leader, Navn = "Skogbrann i Lærdal", Område = "Lærdal",
                Beskrivelse = "Omfattende skogbrann i tørt terreng. Brannvesen og mannskap trengs, og evakuering vurderes.",
                Starttidspunkt = now.AddHours(-6),
                Status =                 IncidentStatus.Active, Prioritet = IncidentPriority.High,
                Breddegrad = 61.0987m, Lengdegrad = 7.4777m
            });
        if (!await db.Hendelser.AnyAsync(h => h.Navn == "Flom i Glomma (avsluttet)"))
            db.Hendelser.Add(new Hendelse
            {
                OpprettetAvID = leader, Navn = "Flom i Glomma (avsluttet)", Område = "Elverum",
                Beskrivelse = "Tidligere flom. Hendelsen er avsluttet.", Starttidspunkt = now.AddDays(-20),
                Status = IncidentStatus.Ended, Prioritet = IncidentPriority.Low,
                Breddegrad = 60.8819m, Lengdegrad = 11.5622m
            });
        await db.SaveChangesAsync();
    }

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var users = services.GetRequiredService<UserManager<Bruker>>();
        async Task<int> Id(string role) =>
            (await users.FindByEmailAsync(IdentitySeeder.DemoAccounts.First(a => a.Role == role).Email))?.Id
            ?? throw new InvalidOperationException("Demokontoene mangler.");
        var publicActor = await Id(AppRoles.OffentligAktor);
        var provider = await Id(AppRoles.Ressursleverandor);
        var dispatch = await Id(AppRoles.DispatchTeam);
        var leader = await Id(AppRoles.Kriseledelse);
        await EnsureIncidentExamplesAsync(db, leader);
        await DemoDataExtraResources.EnsureAsync(db, users, dispatch);
        await DemoDataExtraIncidents.EnsureAsync(db, users, dispatch, leader);
        await DemoDataAssignments.EnsureAsync(db, users, dispatch);
        if (await db.Hendelseslogg.AnyAsync(a => a.Handling == Marker))
        {
            await RemoveLegacyUrgentExamplesAsync(db, publicActor);
            await RefreshInventoryExamplesAsync(db, provider);
            return;
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        int Type(string navn) => SeedData.Ressurstyper.Single(t => t.Navn == navn).Id;
        int Behovstype(string navn) => SeedData.Behovstyper.Single(t => t.Navn == navn).Id;

        Ressurs Resource(string name, string type, string place, decimal lat, decimal lng, string description,
            ResourceStatus status, int createdHoursAgo, decimal antall = 1, string enhet = "stk", bool forbruksvare = false) => new()
        {
            Navn = name, RessurstypeID = Type(type), Stedsnavn = place, Breddegrad = lat, Lengdegrad = lng,
            Beskrivelse = description, EierID = provider, Status = status, TilgjengeligFra = today.AddDays(-2),
            Kontaktperson = "Rita Ressurs", Kontakttelefon = "40000000", Registrert = now.AddHours(-createdHoursAgo),
            Antall = antall, Enhet = enhet, ErForbruksvare = forbruksvare
        };

        var truck = Resource("Terrengbil 4x4", "Kjøretøy", "Hamar", 60.7945m, 11.0680m,
            "To biler. Én kan sendes ut uten at beredskapen tømmes.", ResourceStatus.Available, 30, 2);
        var drone = Resource("Drone med varmekamera", "Drone", "Lillehammer", 61.1153m, 10.4662m,
            "Rekkevidde 6 km, 40 min flytid", ResourceStatus.Requested, 28);
        var generator = Resource("Aggregat 20 kVA", "Generator", "Elverum", 60.8819m, 11.5623m,
            "To aggregater på tilhenger. Ett er i aktivt oppdrag.", ResourceStatus.Available, 26, 2);
        var excavator = Resource("Beltegraver 14 tonn", "Maskin", "Kongsvinger", 60.1904m, 12.0014m,
            "Transport med trailer", ResourceStatus.PendingVerification, 2);
        var water = Resource("Drikkevann", "Utstyr", "Arendal", 58.4615m, 8.7725m,
            "Vann i beredskapstanker.", ResourceStatus.Available, 12, 2, "L", true);
        db.Ressurser.AddRange(truck, drone, generator, excavator, water);

        var flom = new Hendelse
        {
            OpprettetAvID = leader, Navn = "Flom i Glomma", Område = "Innlandet",
            Beskrivelse = "Høy vannstand langs Glomma etter kraftig regn.", Starttidspunkt = now.AddHours(-30),
            Status =             IncidentStatus.Active, Prioritet = IncidentPriority.High,
            Breddegrad = 60.7945m, Lengdegrad = 11.0680m
        };
        db.Hendelser.Add(flom);
        await db.SaveChangesAsync();

        foreach (var (ressurs, hoursAgo) in new[] { (truck, 29), (drone, 27), (generator, 25), (water, 11) })
            db.Verifiseringer.Add(new Verifisering
            {
                RessursID = ressurs.RessursID, VerifisertAvID = dispatch, Tidspunkt = now.AddHours(-hoursAgo),
                Resultat = VerificationResult.Approved
            });

        Behov Need(string type, string description, string place, decimal lat,         decimal lng, NeedPriority priority,
                    NeedStatus status, int antall, int hoursAgo, bool knyttTilFlom) => new()
        {
            BehovstypeID = Behovstype(type), RegistrertAvID = publicActor, Beskrivelse = description,
            Stedsnavn = place, Breddegrad = lat, Lengdegrad = lng, Prioritet = priority, Status = status,
            Antall = antall, Frist = now.AddHours(24 - hoursAgo), Kontaktperson = "Olav Offentlig",
            Kontakttelefon = "40000000", Registrert = now.AddHours(-hoursAgo),
            HendelseID = knyttTilFlom ? flom.HendelseID : null
        };
        var søk = Need("Søk og overvåking", "Søk etter savnet person i skogsområde nord for tettstedet.",
            "Kongsvinger", 60.1904m, 12.0014m, NeedPriority.Planned, NeedStatus.UnderReview, 1, 8, false);
        db.Behov.Add(søk);
        await db.SaveChangesAsync();

        var venter = new Forespørsel
        {
            BehovID = søk.BehovID, RessursID = drone.RessursID, SendtAvID = dispatch,
            Sendt = now.AddHours(-1), Svar = RequestResponse.Pending
        };
        db.Forespørsler.Add(venter);
        // En ventende forespørsel reserverer ressursen, slik som i arbeidsflyten.
        drone.ReservertAntall = venter.Antall;
        await db.SaveChangesAsync();

        void Logg(int actor, AuditAction action, string reason, double hoursAgo, int? resourceId = null,
            int? needId = null, int? requestId = null) =>
            db.Hendelseslogg.Add(new Hendelseslogg
            {
                UtførtAvID = actor, Handling = action, Begrunnelse = reason, Tidspunkt = now.AddHours(-hoursAgo),
                RessursID = resourceId, BehovID = needId, ForespørselID = requestId
            });
        Logg(leader, AuditAction.IncidentCreated, flom.Navn, 30);
        Logg(provider, AuditAction.ResourceRegistered, "Kjøretøy: Terrengbil 4x4", 30, truck.RessursID);
        Logg(dispatch, AuditAction.ResourceApproved, "Godkjent av dispatch.", 29, truck.RessursID);
        Logg(provider, AuditAction.ResourceRegistered, "Drone: Drone med varmekamera", 28, drone.RessursID);
        Logg(dispatch, AuditAction.ResourceApproved, "Godkjent av dispatch.", 27, drone.RessursID);
        Logg(provider, AuditAction.ResourceRegistered, "Generator: Aggregat 20 kVA", 26, generator.RessursID);
        Logg(dispatch, AuditAction.ResourceApproved, "Godkjent av dispatch.", 25, generator.RessursID);
        Logg(provider, AuditAction.ResourceRegistered, "Maskin: Beltegraver 14 tonn", 2, excavator.RessursID);
        Logg(publicActor, AuditAction.NeedRegistered, søk.Beskrivelse, 8, needId: søk.BehovID);
        Logg(dispatch, AuditAction.RequestSent, "Varmekamera trengs til søk i skogen.", 1, drone.RessursID, søk.BehovID, venter.ForespørselID);
        Logg(leader, Marker, "Demodata opprettet.", 0);
        await db.SaveChangesAsync();
    }

    private static async Task RefreshInventoryExamplesAsync(AppDbContext db, int providerId)
    {
        var resources = await db.Ressurser.Where(r => r.EierID == providerId &&
            (r.Navn == "Terrengbil 4x4" || r.Navn == "Aggregat 20 kVA")).ToListAsync();
        foreach (var resource in resources)
        {
            resource.Antall = Math.Max(resource.Antall, 2);
            resource.Enhet = "stk";
        }

        var generator = resources.SingleOrDefault(r => r.Navn == "Aggregat 20 kVA");
        if (generator is not null)
        {
            var hasActiveAssignment = await db.Tildelinger
                .AnyAsync(t => t.Forespørsel!.RessursID == generator.RessursID && t.Fullført == null);
            if (!hasActiveAssignment)
            {
                generator.ReservertAntall = 0;
                generator.Status = ResourceStatus.Available;
            }
        }

        if (resources.Count > 0) await db.SaveChangesAsync();
    }

    private static async Task RemoveLegacyUrgentExamplesAsync(AppDbContext db, int publicActorId)
    {
        var examples = await db.Behov.Where(b => b.RegistrertAvID == publicActorId &&
            (b.Beskrivelse.StartsWith("Evakuering av 12 beboere") ||
             b.Beskrivelse.StartsWith("Strøm til midlertidig mottak"))).ToListAsync();
        if (examples.Count == 0) return;

        var ids = examples.Select(b => b.BehovID).ToList();
        var requests = await db.Forespørsler.Where(f => ids.Contains(f.BehovID)).ToListAsync();
        var requestIds = requests.Select(f => f.ForespørselID).ToList();
        if (requestIds.Count > 0)
            db.Tildelinger.RemoveRange(await db.Tildelinger.Where(t => requestIds.Contains(t.ForespørselID)).ToListAsync());
        db.Forespørsler.RemoveRange(requests);
        db.Behov.RemoveRange(examples);
        await db.SaveChangesAsync();
    }
}
