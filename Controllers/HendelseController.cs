using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using HeimevernetInnlevering1.Services;
using HeimevernetInnlevering1.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Controllers;

/// <summary>Kriseledelsen oppretter og avslutter hendelser (f.eks. «Flom i Glomma») som behov kan knyttes til.</summary>
[Authorize(Roles = AppRoles.DispatchTeam + "," + AppRoles.Kriseledelse)]
public class HendelseController(IIncidentRepository incidents, WorkflowService workflow, Stedssok stedssok,
    UserManager<Bruker> users) : Controller
{
    /// <summary>Flest hendelser en bruker kan feste øverst i listen.</summary>
    private const int MaxPinnedIncidents = 5;

    /// <summary>Antall siste loggføringer som vises på hendelseskortet.</summary>
    private const int CardActivityCount = 4;

    /// <summary>Antall loggføringer som vises i arbeidsrommet.</summary>
    private const int WorkspaceActivityCount = 20;

    private const int FullProgressPercent = 100;

    /// <summary>Navn på tokenene som lagrer brukerens festede og hovedhendelse (Identity-tabellen AspNetUserTokens).</summary>
    private const string TokenProvider = "Profil";
    private const string PinnedToken = "FestetHendelser";
    private const string MainIncidentToken = "Hovedhendelse";

    private async Task FyllHendelserAsync()
    {
        var all = await incidents.ListWithNeedsAsync();
        var hendelser = all
            .OrderBy(h => StatusSortOrder(h.Status))
            .ThenByDescending(h => h.Starttidspunkt).ToList();
        var tildelinger = await incidents.ListAssignmentSummariesAsync();
        var aktører = await incidents.ListActorsAsync();
        var user = await users.GetUserAsync(User);

        var festRå = user is null ? "" : await users.GetAuthenticationTokenAsync(user, TokenProvider, PinnedToken) ?? "";
        var festet = ParseIds(festRå)
            .Where(i => hendelser.Any(h => h.HendelseID == i && h.Status == IncidentStatus.Active))
            .Take(MaxPinnedIncidents).ToHashSet();
        ViewBag.Festet = festet;
        hendelser = hendelser.OrderBy(h => festet.Contains(h.HendelseID) ? 0 : 1).ToList();
        ViewBag.Hendelser = hendelser;
        ViewBag.Kort = hendelser.ToDictionary(h => h.HendelseID, h =>
        {
            var t = tildelinger.Where(x => x.IncidentId == h.HendelseID).ToList();
            var ferdig = t.Count(x => x.Completed);
            var prosent = h.Status == IncidentStatus.Ended ? FullProgressPercent
                : t.Count > 0 ? (int)Math.Round((double)FullProgressPercent * ferdig / t.Count) : 0;
            return new HendelseKort(t.Count, ferdig, t.Select(x => x.ResourceId).Distinct().Count(),
                aktører.Count(a => a.IncidentId == h.HendelseID), prosent, h.Behov.Count);
        });

        var aktive = hendelser.Where(h => h.Status == IncidentStatus.Active).OrderBy(h => h.Starttidspunkt).ToList();
        Hendelse? featured = null;
        if (aktive.Count == 1) featured = aktive[0];
        else if (aktive.Count > 1)
        {
            var saved = user is null ? null : await users.GetAuthenticationTokenAsync(user, TokenProvider, MainIncidentToken);
            featured = aktive.FirstOrDefault(h => h.HendelseID.ToString() == saved) ?? aktive[0];
        }
        featured ??= hendelser.Where(h => h.Status == IncidentStatus.Planned).OrderBy(h => h.Starttidspunkt).FirstOrDefault()
            ?? hendelser.OrderByDescending(h => h.Starttidspunkt).FirstOrDefault();
        ViewBag.HovedId = featured?.HendelseID;
        if (featured is not null)
            ViewBag.Siste = await incidents.ListActivityAsync(featured.HendelseID, CardActivityCount);
    }

    /// <summary>Pågående hendelser først, så planlagte, til slutt avsluttede.</summary>
    private static int StatusSortOrder(IncidentStatus status) => status switch
    {
        IncidentStatus.Active => 0,
        IncidentStatus.Planned => 1,
        _ => 2
    };

    /// <summary>Reads a comma-separated id list; values that are not numbers are ignored instead of throwing.</summary>
    private static IEnumerable<int> ParseIds(string raw) =>
        raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var id) ? id : (int?)null)
            .OfType<int>();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Hovedhendelse(int id)
    {
        var hendelse = await incidents.FindAsync(id);
        var bruker = await users.GetUserAsync(User);
        if (hendelse is null || hendelse.Status != IncidentStatus.Active || bruker is null)
            TempData["WorkflowError"] = "Bare en pågående hendelse kan være hovedhendelse.";
        else
            await users.SetAuthenticationTokenAsync(bruker, TokenProvider, MainIncidentToken, id.ToString());
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Fest(int id)
    {
        var hendelse = await incidents.FindAsync(id);
        var bruker = await users.GetUserAsync(User);
        if (hendelse is null || bruker is null || hendelse.Status != IncidentStatus.Active) return RedirectToAction(nameof(Index));
        var rå = await users.GetAuthenticationTokenAsync(bruker, TokenProvider, PinnedToken) ?? "";
        var liste = ParseIds(rå).ToList();
        if (!liste.Remove(id))
        {
            if (liste.Count >= MaxPinnedIncidents) TempData["WorkflowError"] = $"Du kan feste maks {MaxPinnedIncidents} hendelser.";
            else liste.Add(id);
        }
        await users.SetAuthenticationTokenAsync(bruker, TokenProvider, PinnedToken, string.Join(",", liste));
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        await FyllHendelserAsync();
        return View(new HendelseSkjemaViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Kriseledelse)]
    public async Task<IActionResult> Status(int id, IncidentStatus status)
    {
        try { await workflow.SetIncidentStatusAsync(id, status, User); }
        catch (WorkflowException exception) { TempData["WorkflowError"] = exception.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Kriseledelse)]
    public async Task<IActionResult> Prioritet(int id, IncidentPriority prioritet)
    {
        try { await workflow.SetIncidentPriorityAsync(id, prioritet, User); }
        catch (WorkflowException exception) { TempData["WorkflowError"] = exception.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Kriseledelse)]
    public async Task<IActionResult> Index(HendelseSkjemaViewModel model)
    {
        if (ModelState.IsValid)
        {
            try
            {
                if (model.Location is null)
                {
                    var treff = await stedssok.SøkAsync(model.Område, HttpContext.RequestAborted);
                    if (treff.Count > 0)
                    {
                        model.Breddegrad = treff[0].Location.Latitude;
                        model.Lengdegrad = treff[0].Location.Longitude;
                    }
                }
                await workflow.CreateIncidentAsync(model, User);
                TempData["WorkflowSuccess"] = $"Hendelsen «{model.Navn}» er opprettet.";
                return RedirectToAction(nameof(Index));
            }
            catch (WorkflowException exception)
            {
                ModelState.AddModelError("", exception.Message);
            }
        }
        await FyllHendelserAsync();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Kriseledelse)]
    public async Task<IActionResult> Avslutt(int id)
    {
        try
        {
            await workflow.CloseIncidentAsync(id, User);
            TempData["WorkflowSuccess"] = "Hendelsen er avsluttet.";
        }
        catch (WorkflowException exception)
        {
            TempData["WorkflowError"] = exception.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Arbeidsrom(int id)
    {
        var incident = await incidents.FindAsync(id);
        if (incident is null) return NotFound();

        return View(new IncidentWorkspaceViewModel
        {
            Incident = incident,
            OpenNeeds = await incidents.ListOpenNeedsAsync(id),
            ActiveAssignments = await incidents.ListOpenAssignmentsAsync(id),
            Activity = await incidents.ListActivityAsync(id, WorkspaceActivityCount)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Beslutning(int id, [FromForm] DecisionRequest request)
    {
        var userId = ResourcePermissions.BrukerId(User);
        if (userId is null) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["WorkflowError"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToAction(nameof(Arbeidsrom), new { id });
        }
        if (!await incidents.ExistsAsync(id))
            return NotFound();

        await incidents.AddDecisionAsync(id, userId.Value, request.Note!.Trim());
        TempData["WorkflowSuccess"] = "Beslutningen er lagt til i hendelsesloggen.";
        return RedirectToAction(nameof(Arbeidsrom), new { id });
    }
}
