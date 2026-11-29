using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HeimevernetInnlevering1.Services;

/// <summary>
/// Henter alt som vises på profilsiden: nøkkeltall, snarveier, kontakter, siste aktivitet og oversikten for rollen.
/// Ligger her i stedet for i AccountController, på samme måte som DashboardService for oversiktssiden.
/// </summary>
public class ProfilService(AppDbContext db)
{
    public async Task FyllInnAsync(ProfileViewModel model, int brukerId, IReadOnlyCollection<string> roles, IUrlHelper url)
    {
        LeggTilSnarveier(model, roles);

        // Nøkkeltall for rollene brukeren har.

        if (roles.Contains(AppRoles.Ressursleverandor))
        {
            var resources = db.Ressurser.AsNoTracking().Where(r => r.EierID == brukerId);
            model.Stats.Add(("Mine ressurser", await resources.CountAsync()));
            model.Stats.Add(("Venter på verifisering", await resources.CountAsync(r => r.Status == Statuser.Ressurs.VenterPåVerifisering)));
        }
        if (roles.Contains(AppRoles.OffentligAktor))
        {
            var needs = db.Behov.AsNoTracking().Where(b => b.RegistrertAvID == brukerId);
            model.Stats.Add(("Behov meldt inn", await needs.CountAsync()));
            model.Stats.Add(("Akutte behov", await needs.CountAsync(b => b.Prioritet == Statuser.Prioritet.Akutt && b.Status != Statuser.Behov.Løst)));
        }
        if (roles.Contains(AppRoles.DispatchTeam) || roles.Contains(AppRoles.Kriseledelse))
        {
            model.Stats.Add(("Åpne behov", await db.Behov.AsNoTracking().CountAsync(b => b.Status != Statuser.Behov.Løst)));
            model.Stats.Add(("Akutte behov", await db.Behov.AsNoTracking().CountAsync(b => b.Prioritet == Statuser.Prioritet.Akutt && b.Status != Statuser.Behov.Løst)));
        }
        if (roles.Contains(AppRoles.Ressursleverandor))
            model.Stats.Add(("Aktive leveranser", await db.Tildelinger.AsNoTracking().CountAsync(t => t.Fullført == null && t.Forespørsel!.Ressurs!.EierID == brukerId)));
        if (roles.Contains(AppRoles.OffentligAktor))
            model.Stats.Add(("Løste behov", await db.Behov.AsNoTracking().CountAsync(b => b.RegistrertAvID == brukerId && b.Status == Statuser.Behov.Løst)));
        if (roles.Contains(AppRoles.DispatchTeam) || roles.Contains(AppRoles.Kriseledelse))
        {
            model.Stats.Add(("Aktive tildelinger", await db.Tildelinger.AsNoTracking().CountAsync(t => t.Fullført == null)));
            model.Stats.Add(("Aktive hendelser", await db.Hendelser.AsNoTracking().CountAsync(h => h.Status == Statuser.Hendelse.Aktiv)));
            model.Stats.Add(("Venter på verifisering", await db.Ressurser.AsNoTracking().CountAsync(r => r.Status == Statuser.Ressurs.VenterPåVerifisering)));
        }

        // Alle andre brukere med en rolle, til kontaktlisten.
        var kontakter = await (from u in db.Users.AsNoTracking()
                               join ur in db.UserRoles on u.Id equals ur.UserId
                               join r in db.Roles on ur.RoleId equals r.Id
                               where u.Id != brukerId && r.Name != null && AppRoles.All.Contains(r.Name) && u.Email != "verifisering@gmail.com"
                               orderby u.Fornavn, u.Etternavn
                               select new ProfilKontakt(u.Id, u.Fornavn + " " + u.Etternavn, r.Name!, u.Organisasjon, u.Email ?? u.UserName ?? "", u.PhoneNumber)).ToListAsync();
        model.Kontakter.AddRange(kontakter);

        // De fem siste tingene brukeren har gjort.
        var logg = await db.Hendelseslogg.AsNoTracking().Where(l => l.UtførtAvID == brukerId)
            .OrderByDescending(l => l.Tidspunkt).Take(5).Select(l => new { l.Handling, l.Begrunnelse, l.Tidspunkt }).ToListAsync();
        model.Aktivitet.AddRange(logg.Select(l => (l.Handling, l.Begrunnelse, l.Tidspunkt)));
        await ByggOversiktAsync(model, brukerId, roles, url);
    }

    /// <summary>Oversikten øverst på profilsiden. Innholdet avhenger av hvilken rolle brukeren har.</summary>
    private async Task ByggOversiktAsync(ProfileViewModel model, int uid, IReadOnlyCollection<string> roles, IUrlHelper url)
    {
        var ov = model.Ov;
        // Små hjelpere: lenke til en side, farge på prioritet og status, og forkortet tekst.
        string Lenke(string c, string a, object? r = null) => url.Action(a, c, r) ?? "#";
        (string, string) PrioritetChip(string p) => p == Statuser.Prioritet.Akutt ? ("Akutt", "c-red") : ("Planlagt", "c-gray");
        (string, string) StatusChip(string s) => s switch
        {
            Statuser.Behov.Ny => ("Ny", "c-blue"), Statuser.Behov.Vurderes => ("Vurderes", "c-amber"),
            Statuser.Behov.Tildelt => ("Tildelt", "c-blue"), _ => ("Løst", "c-green")
        };
        string Kort(string s, int n = 60) => s.Length <= n ? s : s[..n].TrimEnd() + "…";
        var erKriseledelse = roles.Contains(AppRoles.Kriseledelse);
        var erDispatch = roles.Contains(AppRoles.DispatchTeam);
        var erLeverandør = roles.Contains(AppRoles.Ressursleverandor);

        var ulest = await db.Meldinger.AsNoTracking().CountAsync(m => m.MottakerID == uid && m.Lest == null);
        var aktiveH = await db.Hendelser.AsNoTracking().Where(h => h.Status == Statuser.Hendelse.Aktiv).OrderBy(h => h.Starttidspunkt).ToListAsync();
        var aktiveTild = db.Tildelinger.AsNoTracking().Where(t => t.Fremdrift != Statuser.Fremdrift.Fullført);
        var åpne = db.Behov.AsNoTracking().Where(b => b.Status != Statuser.Behov.Løst);
        var udekkede = (await db.Behov.AsNoTracking().Include(b => b.Forespørsler).ThenInclude(f => f.Tildeling)
            .Where(b => b.Status != Statuser.Behov.Løst).ToListAsync())
            .Where(b => b.Mangler > 0).Select(b => new { b.BehovID, b.Prioritet, b.RegistrertAvID }).ToList();
        var udekkedeAkutte = udekkede.Where(b => b.Prioritet == Statuser.Prioritet.Akutt).Select(b => b.BehovID).ToList();
        var udekkedeOrd = udekkede.Where(b => b.Prioritet != Statuser.Prioritet.Akutt).Select(b => b.BehovID).ToList();
        var akutte = åpne.Where(b => udekkedeAkutte.Contains(b.BehovID));
        var hovedToken = await db.UserTokens.AsNoTracking().Where(x => x.UserId == uid && x.LoginProvider == Brukerinnstillinger.Provider && x.Name == Brukerinnstillinger.Hovedhendelse).Select(x => x.Value).FirstOrDefaultAsync();
        var festToken = await db.UserTokens.AsNoTracking().Where(x => x.UserId == uid && x.LoginProvider == Brukerinnstillinger.Provider && x.Name == Brukerinnstillinger.FestetHendelser).Select(x => x.Value).FirstOrDefaultAsync();
        var festet = (festToken ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var i) ? i : -1).ToList();
        Hendelse? hovedH = aktiveH.Count == 1 ? aktiveH[0] : aktiveH.FirstOrDefault(x => x.HendelseID.ToString() == hovedToken) ?? aktiveH.FirstOrDefault();
        var venterVerif = db.Ressurser.AsNoTracking().Where(WorkflowEligibility.TrengerVerifisering(DateTime.UtcNow));
        var logQuery = db.Hendelseslogg.AsNoTracking().OrderByDescending(l => l.Tidspunkt);

        OvRad Logg(string h, string d, DateTime t) => new() { Tittel = ShellService.Menneskelig(h), Under = d, Tid = t };
        OvRad HRad(Hendelse h, string knapp, string url) => new()
        {
            Tittel = h.Navn, Under = $"Pågående · Startet {h.Starttidspunkt.ToLocalTime():dd.MM HH:mm}", Tekst = h.Beskrivelse,
            Chip = h.Prioritet == Statuser.HendelsePrioritet.Hoy ? "Høy prioritet" : h.Prioritet == Statuser.HendelsePrioritet.Medium ? "Middels prioritet" : "Lav prioritet",
            ChipK = h.Prioritet == Statuser.HendelsePrioritet.Hoy ? "c-red" : h.Prioritet == Statuser.HendelsePrioritet.Medium ? "c-amber" : "c-gray",
            Knapp = knapp, Url = url, Ikon = h.Navn
        };
        async Task<List<OvRad>> BehovRader(IQueryable<Behov> q, string knapp, int n = 3, string anker = "#behov-") =>
            (await q.Include(b => b.Behovstype).OrderByDescending(b => b.Registrert).Take(n).ToListAsync()).Select(b =>
            {
                var (pc, pk) = PrioritetChip(b.Prioritet); var (sc, sk) = StatusChip(b.Status);
                return new OvRad { Tittel = $"{b.Behovstype?.Navn}: {Kort(b.Beskrivelse, 46)}", Under = b.Stedsnavn, Chip = pc, ChipK = pk, Chip2 = sc, Chip2K = sk, Tid = b.Registrert, Knapp = knapp, Url = Lenke("Home", "Dashboard") + (anker.EndsWith("-") ? anker + b.BehovID : anker), Ikon = b.Behovstype?.Navn ?? "" };
            }).ToList();

        if (erKriseledelse)
        {
            // Kriseledelsen: hovedhendelsen, udekkede behov og hvor mye av ressursene som er i bruk.
            ov.Stats.Add(new("Aktive hendelser", aktiveH.Count, "alarm"));
            ov.Stats.Add(new("Akutte behov", await akutte.CountAsync(), "layers"));
            ov.Stats.Add(new("Åpne behov", udekkede.Count, "hammer"));
            ov.Stats.Add(new("Meldinger", ulest, "chat", ulest > 0 ? $"{ulest} ulest" : null));
            var h = hovedH;
            if (h is not null)
            {
                ov.Hoved = HRad(h, "Åpne arbeidsrom", Lenke("Hendelse", "Arbeidsrom", new { id = h.HendelseID }));
                ov.HovedBehov = await db.Behov.CountAsync(b => b.HendelseID == h.HendelseID);
            }
            foreach (var fh in aktiveH.Where(x => festet.Contains(x.HendelseID)).OrderBy(x => x.HendelseID == hovedH?.HendelseID ? 0 : 1).ThenBy(x => x.Starttidspunkt).Take(5)) ov.Hendelser.Add(HRad(fh, "Arbeidsrom", Lenke("Hendelse", "Arbeidsrom", new { id = fh.HendelseID })));
            ov.A.AddRange(await BehovRader(åpne.Where(b => udekkedeOrd.Contains(b.BehovID) || udekkedeAkutte.Contains(b.BehovID)).OrderByDescending(b => b.Prioritet == Statuser.Prioritet.Akutt), "Se sak"));
            ov.ResTilgjengelig = await db.Ressurser.CountAsync(r => r.Status == Statuser.Ressurs.Tilgjengelig);
            ov.ResAktive = await aktiveTild.CountAsync();
            ov.ResVenter = await db.Forespørsler.CountAsync(f => f.Svar == Statuser.Svar.Venter);
            var tot = await db.Ressurser.SumAsync(r => (decimal?)r.Antall) ?? 0; var res = await db.Ressurser.SumAsync(r => (decimal?)r.ReservertAntall) ?? 0;
            ov.Utnyttelse = tot > 0 ? (int)Math.Round(res / tot * 100) : 0;
            ov.Aktivitet.AddRange((await logQuery.Take(3).ToListAsync()).Select(l => Logg(l.Handling, l.Begrunnelse, l.Tidspunkt)));
        }
        else if (erDispatch)
        {
            // Dispatch: A = akutte behov, B = godtatte forespørsler som kan tildeles, C = ressurser som venter på verifisering.
            ov.AntA = await akutte.CountAsync(); ov.AntB = await db.Forespørsler.CountAsync(f => f.Svar == Statuser.Svar.Godtatt && f.Tildeling == null); ov.AntC = await venterVerif.CountAsync();
            ov.Stats.Add(new("Åpne behov", udekkedeOrd.Count, "clipboard"));
            ov.Stats.Add(new("Akutte behov", ov.AntA, "warning"));
            ov.Stats.Add(new("Forespørsler", await db.Forespørsler.CountAsync(f => f.Svar == Statuser.Svar.Venter || (f.Svar == Statuser.Svar.Godtatt && f.Tildeling == null)), "mail"));
            ov.Stats.Add(new("Aktive tildelinger", await aktiveTild.CountAsync(), "layers"));
            ov.Stats.Add(new("Venter på verifisering", ov.AntC, "shield"));
            ov.A.AddRange(await BehovRader(akutte, "Håndter"));
            ov.B.AddRange((await db.Forespørsler.AsNoTracking().Include(f => f.Ressurs).ThenInclude(r => r!.Eier).Where(f => f.Svar == Statuser.Svar.Godtatt && f.Tildeling == null)
                .OrderByDescending(f => f.Svart).Take(3).ToListAsync()).Select(f => new OvRad
                {
                    Tittel = f.Ressurs?.Eier?.Organisasjon ?? f.Ressurs?.Navn ?? "Leverandør", Under = $"Svar på forespørsel #F-{f.ForespørselID}: {(f.Svar == Statuser.Svar.Godtatt ? "godtatt" : "avslått")}",
                    Tid = f.Svart, Knapp = "Vurder", Url = Lenke("Home", "Dashboard") + "#foresporsel-" + f.ForespørselID, Ikon = f.Ressurs?.Navn ?? ""
                }));
            ov.C.AddRange((await venterVerif.Include(r => r.Eier).Include(r => r.Ressurstype).OrderBy(r => r.Registrert).Take(3).ToListAsync()).Select(r => new OvRad
            {
                Tittel = $"{r.Navn}{(r.Antall > 1 ? $" ({r.Antall:0.##})" : "")}", Under = r.Eier?.Organisasjon ?? "", Tid = r.Registrert, Knapp = "Verifiser", Url = Lenke("Home", "Dashboard") + "#verifisering-" + r.RessursID, Ikon = r.Ressurstype?.Navn ?? ""
            }));
            foreach (var h in aktiveH.Where(x => festet.Contains(x.HendelseID)).OrderBy(x => x.HendelseID == hovedH?.HendelseID ? 0 : 1).ThenBy(x => x.Starttidspunkt).Take(5)) ov.Hendelser.Add(HRad(h, "Arbeidsrom", Lenke("Hendelse", "Arbeidsrom", new { id = h.HendelseID })));
            var mine = await db.Forespørsler.CountAsync(f => f.SendtAvID == uid);
            ov.Oppgaver.Add(("Verifisere nye ressurser", ov.AntC == 0));
            ov.Oppgaver.Add(("Sende forespørsler og opprette tildelinger", mine > 0));
            ov.Oppgaver.Add(("Følge leveranser til de er fullført", !await aktiveTild.AnyAsync()));
            ov.Oppgaver.Add(("Koordinere akutte behov med relevante aktører", ov.AntA == 0));
            ov.Oppgaver.Add(("Oppdatere hendelser og gi status i arbeidsrom", aktiveH.Count == 0));
            ov.Aktivitet.AddRange((await logQuery.Where(l => l.UtførtAvID == uid).Take(3).ToListAsync()).Select(l => Logg(l.Handling, l.Begrunnelse, l.Tidspunkt)));
        }
        else if (erLeverandør)
        {
            // Ressursleverandør: egne ressurser, forespørsler som venter på svar og pågående leveranser.
            var mine = db.Ressurser.AsNoTracking().Where(r => r.EierID == uid);
            var venter = db.Forespørsler.AsNoTracking().Where(f => f.Svar == Statuser.Svar.Venter && f.Ressurs!.EierID == uid);
            var mineTild = aktiveTild.Where(t => t.Forespørsel!.Ressurs!.EierID == uid);
            ov.Stats.Add(new("Mine ressurser", await mine.CountAsync(), "truck"));
            ov.Stats.Add(new("Tilgjengelige", await mine.CountAsync(r => r.Status == Statuser.Ressurs.Tilgjengelig), "check"));
            ov.Stats.Add(new("Forespørsler til meg", await venter.CountAsync(), "doc"));
            ov.Stats.Add(new("Aktive leveranser", await mineTild.CountAsync(), "layers"));
            ov.Stats.Add(new("Venter på verifisering", await mine.CountAsync(r => r.Status == Statuser.Ressurs.VenterPåVerifisering), "shield"));
            ov.A.AddRange((await mine.Include(r => r.Ressurstype).Where(r => r.Status == Statuser.Ressurs.VenterPåVerifisering).Take(3).ToListAsync()).Select(r => new OvRad
            { Tittel = r.Navn, Under = $"Venter på verifisering · Registrert {r.Registrert.ToLocalTime():dd.MM HH:mm}", Knapp = "Se ressurs", Url = Lenke("Home", "Resources") + "#ressurs-" + r.RessursID, Ikon = r.Ressurstype?.Navn ?? "" }));
            ov.A.AddRange((await venter.Include(f => f.Ressurs).Include(f => f.Behov).Take(3).ToListAsync()).Select(f => new OvRad
            { Tittel = $"Forespørsel: {f.Ressurs?.Navn}", Under = $"Venter på svar · {f.Behov?.Stedsnavn}", Knapp = "Svar", Url = Lenke("Home", "Dashboard") + "#innkommende-" + f.ForespørselID, Ikon = "doc" }));
            ov.AntA = ov.A.Count;
            foreach (var g in (await mine.Include(r => r.Ressurstype).ToListAsync()).GroupBy(r => r.Ressurstype?.Navn ?? "Annet"))
                ov.Typer.Add((g.Key, g.Count(), g.Count(r => r.Status == Statuser.Ressurs.Tilgjengelig)));
            ov.AntB = await mineTild.CountAsync();
            ov.Leveranser.AddRange((await mineTild.Include(t => t.Forespørsel!).ThenInclude(f => f.Ressurs).ThenInclude(r => r!.Ressurstype).Include(t => t.Forespørsel!).ThenInclude(f => f.Behov)
                .OrderByDescending(t => t.Tildelt).Take(4).ToListAsync()).Select(t => new OvRad
                {
                    Tittel = t.Forespørsel!.Ressurs!.Navn, Under = t.Forespørsel.Behov?.Stedsnavn ?? "", Tekst = $"{t.Forespørsel.Antall:0.##} {t.Forespørsel.Ressurs.Enhet}",
                    Chip = Statuser.Visning(t.Fremdrift), ChipK = t.Fremdrift == Statuser.Fremdrift.PåVei ? "c-blue" : "c-green",
                    Knapp = t.Fremdrift == Statuser.Fremdrift.Bekreftet ? "Planlegg rute" : t.Fremdrift == Statuser.Fremdrift.PåVei ? "Oppdater status" : "Bekreft levering",
                    Url = Lenke("Home", "Resources") + "#ressurs-" + t.Forespørsel.Ressurs.RessursID, Ikon = t.Forespørsel.Ressurs.Ressurstype?.Navn ?? ""
                }));
            ov.Aktivitet.AddRange((await logQuery.Where(l => l.UtførtAvID == uid).Take(3).ToListAsync()).Select(l => Logg(l.Handling, l.Begrunnelse, l.Tidspunkt)));
        }
        else
        {
            // Offentlig aktør: egne behov og aktive hendelser.
            var mine = db.Behov.AsNoTracking().Where(b => b.RegistrertAvID == uid);
            ov.Stats.Add(new("Mine behov", await mine.CountAsync(), "clipboard"));
            ov.Stats.Add(new("Behov under behandling", await mine.CountAsync(b => b.Status == Statuser.Behov.Ny || b.Status == Statuser.Behov.Vurderes), "refresh"));
            ov.Stats.Add(new("Akutte behov", udekkede.Count(b => b.Prioritet == Statuser.Prioritet.Akutt && b.RegistrertAvID == uid), "warning"));
            ov.Stats.Add(new("Aktive hendelser", aktiveH.Count, "signal"));
            ov.Stats.Add(new("Meldinger", ulest, "mail"));
            ov.A.AddRange(await BehovRader(mine, "Åpne", 4, "#mine-behov"));
            foreach (var h in aktiveH.Take(2)) ov.Hendelser.Add(HRad(h, "Åpne hendelse", Lenke("Home", "Map")));
            var ids = await mine.Select(b => b.BehovID).ToListAsync();
            ov.Aktivitet.AddRange((await logQuery.Where(l => l.BehovID != null && ids.Contains(l.BehovID.Value)).Take(3).ToListAsync()).Select(l => Logg(l.Handling, l.Begrunnelse, l.Tidspunkt)));
        }

        // Hvert tall i oversikten blir en lenke til stedet der man kan gjøre noe med det.
        string D(string anker) => Lenke("Home", "Dashboard") + "#" + anker;
        var mål = new Dictionary<string, string>
        {
            ["Aktive hendelser"] = erKriseledelse ? Lenke("Hendelse", "Index") : Lenke("Home", "Map"),
            ["Akutte behov"] = erKriseledelse ? D("behov-prioritet") : erDispatch ? D("akutte-behov") : D("mine-akutte-behov"),
            ["Beslutninger venter"] = D("behov-prioritet"),
            ["Meldinger"] = Lenke("Messages", "Inbox"),
            ["Åpne behov"] = erKriseledelse ? D("situasjonsbilde") : D("apne-behov"),
            ["Forespørsler"] = D("foresporsler"),
            ["Aktive tildelinger"] = D("tildelinger"),
            ["Venter på verifisering"] = erDispatch ? D("verifiseringskoe") : Lenke("Home", "Resources"),
            ["Mine ressurser"] = Lenke("Home", "Resources"),
            ["Tilgjengelige"] = Lenke("Home", "Resources"),
            ["Forespørsler til meg"] = D("mine-foresporsler"),
            ["Aktive leveranser"] = Lenke("Home", "Resources"),
            ["Mine behov"] = D("mine-behov"),
            ["Behov under behandling"] = D("behov-under-behandling")
        };
        for (var i = 0; i < ov.Stats.Count; i++)
            if (mål.TryGetValue(ov.Stats[i].Label, out var adresse)) ov.Stats[i] = ov.Stats[i] with { Url = adresse };
    }

    public static string Ansvarsområde(IReadOnlyCollection<string> roles) =>
        roles.Contains(AppRoles.Kriseledelse) ? "Overordnet ledelse og brukeradministrasjon"
        : roles.Contains(AppRoles.DispatchTeam) ? "Koordinering av behov, forespørsler og leveranser"
        : roles.Contains(AppRoles.Ressursleverandor) ? "Ressurser og beholdning"
        : roles.Contains(AppRoles.OffentligAktor) ? "Meldte behov og oppfølging" : "Ikke angitt";

    // Snarveiene på profilsiden, ut fra hva rollen kan gjøre.
    private static void LeggTilSnarveier(ProfileViewModel model, IReadOnlyCollection<string> roles)
    {
        model.Shortcuts.Add(("Oversikt", "Se status og det som krever handling nå.", "Home", "Dashboard"));
        model.Shortcuts.Add(("Kart", "Ressurser og akutte behov på kartet.", "Home", "Map"));
        if (roles.Contains(AppRoles.OffentligAktor))
            model.Shortcuts.Add(("Meld behov", "Send inn et nytt behov med sted.", "Behov", "Registrer"));
        if (roles.Contains(AppRoles.Ressursleverandor))
            model.Shortcuts.Add(("Mine ressurser", "Se, rediger og følg opp ressursene dine.", "Home", "Mine"));
        if (roles.Contains(AppRoles.DispatchTeam) || roles.Contains(AppRoles.Kriseledelse))
            model.Shortcuts.Add(("Hendelser", "Koordiner hendelser og tildelinger.", "Hendelse", "Index"));
        if (roles.Contains(AppRoles.Kriseledelse))
            model.Shortcuts.Add(("Brukere", "Administrer kontoer og roller.", "Admin", "Index"));
    }
}
