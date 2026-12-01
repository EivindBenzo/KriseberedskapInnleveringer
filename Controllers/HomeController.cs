using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using HeimevernetInnlevering1.Services;
using HeimevernetInnlevering1.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Controllers;

/// <summary>Forside, oversikt, ressurskart og ressurslisten.</summary>
[Authorize(Roles = AppRoles.Any)]
public class HomeController(
    IResourceRepository resources,
    IIncidentRepository incidents,
    INeedRepository needs,
    IUserRepository users,
    IPlaceGeocoder geocoder,
    WorkflowService workflow,
    Stedssok stedssok,
    IMapPanelRenderer panelRenderer) : Controller
{
    /// <summary>Hvor mange av en kontakts siste handlinger som vises i kontaktlisten.</summary>
    private const int ContactActivityCount = 3;

    /// <summary>Hvor mange handlinger som hentes totalt for alle kontaktene før de fordeles per kontakt.</summary>
    private const int ContactActivityLookup = 400;

    /// <summary>Hvor mange av en kontakts ressurser som vises i kontaktlisten.</summary>
    private const int ContactResourceCount = 8;

    /// <summary>Hvor mange rader som vises i ressurshistorikken (kun kriseledelsen).</summary>
    private const int ResourceHistoryRows = 500;

    /// <summary>Hvor mange handlinger som hentes for aktivitetslisten på ressursoversikten.</summary>
    private const int ResourceActivityLookup = 600;

    /// <summary>Hvor mange handlinger som vises per ressurs i oversikten.</summary>
    private const int ResourceActivityPerResource = 3;

    /// <summary>Navnet på ressurstypen når typen ikke er kjent.</summary>
    private const string UnknownType = "Ukjent";

    private ResourceFilter? _mapFilter;

    /// <summary>Faste steder for demokontoene, slik at kontaktlisten har et sted å vise.</summary>
    private static readonly Dictionary<string, string> DemoPlaces = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dispatch@gmail.com"] = "Lillehammer", ["kriseledelse@gmail.com"] = "Hamar", ["ressurs@gmail.com"] = "Gjøvik",
        ["logistikk@gmail.com"] = "Elverum", ["politi@gmail.com"] = "Hamar", ["energi@gmail.com"] = "Kongsvinger",
        ["transport@gmail.com"] = "Lillehammer", ["kommune@gmail.com"] = "Lillehammer", ["samband@gmail.com"] = "Hamar"
    };

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Dashboard([FromServices] DashboardService dashboard) =>
        View(await dashboard.BuildAsync(User, DateTime.UtcNow));

    /// <summary>Kontaktlisten. Viser bare den aktiviteten som faktisk finnes i loggen.</summary>
    [HttpGet]
    public async Task<IActionResult> Contacts()
    {
        var contacts = await users.ListContactsAsync();
        var ids = contacts.Select(c => c.UserId).ToList();
        var owned = await users.ListResourcesOwnedByAsync(ids);
        var log = await users.ListRecentActivityAsync(ids, ContactActivityLookup);
        var result = contacts.Select(contact =>
        {
            var own = owned.Where(r => r.OwnerId == contact.UserId).ToList();
            var place = DemoPlaces.GetValueOrDefault(contact.Email)
                        ?? own.Select(r => NorwegianPlaces.Display(r.Place, r.Latitude, r.Longitude)).FirstOrDefault();
            var activity = log.Where(l => l.UserId == contact.UserId).Take(ContactActivityCount)
                .Select(l => new ContactActivity(l.Action.Label(), l.Time)).ToList();
            return contact with { Place = place, Resources = own.Select(r => r.Name).Take(ContactResourceCount).ToList(), Activity = activity };
        }).ToList();
        return View(result);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View();
    }

    // ---------- Kart og registrering av ressurs ----------

    /// <summary>
    /// Kartsiden. Alt som vises lages her på serveren:
    /// <list type="bullet">
    /// <item><c>type</c> filtrerer på ressurstype («Annet» = typer brukerne har lagt til selv).</item>
    /// <item><c>sted</c> er «Finn sted»: kartet flyttes til stedet.</item>
    /// <item><c>focus</c> er en ressurs som skal vises: kartet zoomer inn og kortet i listen åpnes.</item>
    /// </list>
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Map(string? type = null, string? query = null, string? city = null, bool mine = false,
        bool eligible = false, string? sted = null, int? focus = null)
    {
        _mapFilter = ResourceFilter.For(User, type, query, city, mine, eligible);
        ViewBag.MapFilter = _mapFilter;
        await LoadResourcesAsync();

        var view = KartVisning.Standard;
        if (!string.IsNullOrWhiteSpace(sted))
        {
            var matches = await stedssok.SøkAsync(sted, HttpContext.RequestAborted);
            view = matches.Count == 0
                ? view with { Melding = $"Fant ikke «{sted.Trim()}». Prøv et annet stedsnavn." }
                : new KartVisning(matches[0].Location, KartVisning.PlaceZoom)
                {
                    Melding = $"Viser {matches[0].Label}.",
                    Stedsforslag = matches.Skip(1).ToList()
                };
        }
        var model = await NewResourceFormAsync();
        await ByggKart(model, view, focus);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Ressursleverandor)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Map(RessursSkjemaViewModel model)
    {
        await ResolveResourceFormAsync(model);
        if (ModelState.IsValid)
        {
            try
            {
                var id = await workflow.RegisterResourceAsync(model, User);
                TempData["MapSuccess"] = $"{model.Ressurstype} «{model.Navn}» ble registrert ved {model.Stedsnavn} og venter på verifisering.";
                return RedirectToAction(nameof(Map), null, new { focus = id }, "ressurs-" + id);
            }
            catch (WorkflowException exception)
            {
                ModelState.AddModelError("", exception.Message);
            }
        }
        await LoadResourcesAsync();
        await ByggKart(model);
        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Ressursleverandor)]
    public async Task<IActionResult> Edit(int id)
    {
        var resource = await resources.FindWithTypeAsync(id);
        if (resource is null) return NotFound();
        if (!ResourcePermissions.CanManage(User, resource.EierID)) return Forbid();
        ViewBag.EditId = id;
        await LoadResourcesAsync();
        var model = new RessursSkjemaViewModel
        {
            Navn = resource.Navn,
            Ressurstype = resource.Ressurstype!.Navn,
            Beskrivelse = resource.Beskrivelse,
            Antall = resource.Antall,
            Enhet = resource.Enhet,
            ErForbruksvare = resource.ErForbruksvare,
            TilgjengeligFra = resource.TilgjengeligFra,
            TilgjengeligTil = resource.TilgjengeligTil,
            Kontaktperson = resource.Kontaktperson,
            Kontakttelefon = resource.Kontakttelefon,
            Stedsnavn = resource.Stedsnavn,
            Breddegrad = resource.Location.Latitude,
            Lengdegrad = resource.Location.Longitude
        };
        await ByggKart(model);
        return View("Map", model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Ressursleverandor)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RessursSkjemaViewModel model)
    {
        var resource = await resources.FindWithTypeAsync(id);
        if (resource is null) return NotFound();
        if (!ResourcePermissions.CanManage(User, resource.EierID)) return Forbid();
        await ResolveResourceFormAsync(model);
        if (ModelState.IsValid)
        {
            try
            {
                var reverify = await workflow.UpdateResourceAsync(id, model, User);
                TempData["MapSuccess"] = reverify
                    ? "Ressursen er oppdatert og venter på ny verifisering."
                    : "Ressursen er oppdatert.";
                return RedirectToAction(nameof(Map), null, new { focus = id }, "ressurs-" + id);
            }
            catch (WorkflowException exception)
            {
                ModelState.AddModelError("", exception.Message);
            }
        }
        ViewBag.EditId = id;
        await LoadResourcesAsync();
        await ByggKart(model);
        return View("Map", model);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Ressursleverandor)]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await resources.FindWithTypeAsync(id);
        if (resource is null) return NotFound();
        if (!ResourcePermissions.CanManage(User, resource.EierID)) return Forbid();
        return View(resource);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = AppRoles.Ressursleverandor)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var resource = await resources.FindWithTypeAsync(id);
        if (resource is null) return NotFound();
        if (!ResourcePermissions.CanManage(User, resource.EierID)) return Forbid();
        try
        {
            await workflow.DeleteResourceAsync(id, User, "Bekreftet sletting fra ressursoversikten.");
        }
        catch (WorkflowException exception)
        {
            ModelState.AddModelError("", exception.Message);
            var current = await resources.FindWithTypeAsync(id);
            return current is null ? NotFound() : View("Delete", current);
        }
        TempData["MapSuccess"] = "Ressursen er slettet.";
        return RedirectToAction(nameof(Map));
    }

    // ---------- Ressursoversikt ----------

    [HttpGet]
    public IActionResult Data(string? type) => RedirectToAction(nameof(Resources), new { type });

    [HttpGet]
    public IActionResult Verify(string? type) => RedirectToAction(nameof(Resources), new { type });

    [HttpGet]
    public Task<IActionResult> Mine(string? type, string? query, bool eligible = false) =>
        Resources(type, query, true, eligible);

    [HttpGet]
    public async Task<IActionResult> Resources(string? type, string? query, bool mine = false, bool eligible = false,
        string? city = null, bool history = false, string? sort = null)
    {
        ViewBag.Sort = sort;
        if (history && !User.IsInRole(AppRoles.Kriseledelse)) return Forbid();
        ViewBag.SelectedType = type;
        ViewBag.Query = query;
        ViewBag.Mine = mine;
        ViewBag.Eligible = eligible;
        ViewBag.City = ResourceCity.Normalize(city);
        ViewBag.ResourceHistory = history;
        var model = history
            ? new DataPageViewModel { History = await resources.ListRegistrationHistoryAsync(ResourceHistoryRows) }
            : await BuildDataModelAsync(type, query, mine, eligible, city);
        return View("Verify", model);
    }

    private async Task LoadResourcesAsync()
    {
        ViewBag.Resources = await resources.LoadAsync(
            _mapFilter ?? ResourceFilter.For(User, null, null, null, false, false), DateTime.UtcNow);
        ViewBag.Ressurstyper = await resources.ListTypeNamesAsync();
    }

    /// <summary>
    /// Lager innholdet i kartet: hvor det starter, én markør per ressurs, akutt behov og hendelse,
    /// og hvilke skjemafelt et klikk i kartet skal fylle ut når skjemaet er åpent.
    /// </summary>
    private async Task ByggKart(RessursSkjemaViewModel model, KartVisning? center = null, int? focus = null)
    {
        var mapResources = (ViewBag.Resources as List<Ressurs>) ?? [];
        var editingId = ViewBag.EditId as int?;
        var selected = model.Location is { IsValid: true } point ? point : (Coordinate?)null;
        center ??= KartVisning.Standard;

        var focused = mapResources.FirstOrDefault(r => r.RessursID == focus);
        if (focused is not null) center = new KartVisning(focused.Location, KartVisning.FocusedResourceZoom);
        else if (selected is { } chosen) center = new KartVisning(chosen, KartVisning.SelectedPointZoom);

        var deliveries = await resources.LatestDeliveriesAsync(mapResources.Select(r => r.RessursID).ToList());
        var markers = new List<KartMarkor>();
        // Ressursen som redigeres vises som den flyttbare markøren, ikke som en vanlig markør.
        foreach (var resource in mapResources.Where(r => r.RessursID != editingId))
            markers.Add(await ResourceMarkerAsync(resource, focus, deliveries.GetValueOrDefault(resource.RessursID)));

        if (User.Identity?.IsAuthenticated == true)
        {
            foreach (var need in await needs.ListUnresolvedUrgentAsync())
                markers.Add(await UrgentNeedMarkerAsync(need));
            foreach (var incident in await incidents.ListMappableAsync())
                markers.Add(await IncidentMarkerAsync(incident));
        }

        var registering = User.IsInRole(AppRoles.Ressursleverandor) && (editingId is not null || !ModelState.IsValid
            || HttpContext.Request.Query["register"].ToString() == "true");
        ViewBag.Focus = focus;
        ViewBag.Kart = center with
        {
            Markorer = markers,
            Plassering = registering ? new KartPlassering("latitude", "longitude", "selectedPlace", selected) : null
        };
    }

    private async Task<KartMarkor> ResourceMarkerAsync(Ressurs resource, int? focus, ResourceDelivery? delivery)
    {
        var typeName = resource.Ressurstype?.Navn ?? UnknownType;
        var status = ResourceOperationalStatus.From(resource, DateTime.UtcNow);
        var icon = Url.Content(RessursIkon.Sti(typeName, status));
        var link = Url.Action(nameof(Map), new { focus = resource.RessursID }) + "#ressurs-" + resource.RessursID;
        var approvedUntil = WorkflowEligibility.GodkjentTil(resource);

        var chips = new List<MapPanelChip>
        {
            new(status.Availability, status.IsEligible ? MapPanelChipKind.Ok : MapPanelChipKind.Warn),
            new($"Godkjenning: {status.Verification}", MapPanelChipKind.Info)
        };
        string? deliveryLabel = null;
        if (delivery is not null)
        {
            deliveryLabel = delivery.Completed ? "Fullført" : delivery.Progress.Label();
            chips.Add(new MapPanelChip($"Leveranse: {deliveryLabel}", MapPanelChipKind.Info));
        }

        var panel = await panelRenderer.RenderAsync(ControllerContext, new MapPanelViewModel
        {
            Kicker = $"Ressurs · {typeName}",
            Title = resource.Navn,
            IconUrl = icon,
            Place = NorwegianPlaces.Display(resource.Stedsnavn, resource.Breddegrad, resource.Lengdegrad),
            ContactPerson = resource.Kontaktperson,
            Phone = resource.Kontakttelefon,
            Chips = chips,
            Overview =
            [
                new("Beholdning", $"{resource.TilgjengeligAntall:0.##} av {resource.Antall:0.##} {resource.Enhet} tilgjengelig"),
                new("Tilgjengelig", $"fra {resource.TilgjengeligFra:dd.MM.yyyy}"
                    + (resource.TilgjengeligTil is DateOnly until ? $" til {until:dd.MM.yyyy}" : "")),
                new("Type", typeName)
            ],
            Description = resource.Beskrivelse,
            Status =
            [
                new("Tilgjengelighet", status.Availability),
                new("Godkjenning", status.Verification),
                new("Godkjent til", approvedUntil?.ToString("dd.MM.yyyy HH:mm") + " UTC"),
                new("Registrert", resource.Registrert.ToString("dd.MM.yyyy HH:mm") + " UTC")
            ],
            Location = resource.Location,
            LinkUrl = link,
            LinkText = "Se detaljer",
            RequestUrl = User.IsInRole(AppRoles.DispatchTeam) ? Url.Action("Dashboard", "Home") : null,
            Hint = status.IsEligible ? "Klar til å forespørres." : "Sjekk status før tildeling."
        });
        return new KartMarkor(resource.Location, icon, $"{resource.Navn} ({typeName}) – {status.Availability}", panel,
            resource.RessursID == focus, false, deliveryLabel, resource.RessursID, status.IsEligible);
    }

    private async Task<KartMarkor> UrgentNeedMarkerAsync(Behov need)
    {
        var resourceType = need.Behovstype?.PassendeRessurstyper.FirstOrDefault()?.Ressurstype?.Navn;
        var icon = Url.Content(RessursIkon.Sti(resourceType));
        var deadline = need.Frist?.ToString("dd.MM.yyyy HH:mm") + " UTC";
        var panel = await panelRenderer.RenderAsync(ControllerContext, new MapPanelViewModel
        {
            Kicker = "Akutt behov",
            Title = need.Behovstype?.Navn ?? "Behov",
            IconUrl = icon,
            IsUrgent = true,
            Place = NorwegianPlaces.Display(need.Stedsnavn, need.Breddegrad, need.Lengdegrad),
            ContactPerson = need.Kontaktperson,
            Phone = need.Kontakttelefon,
            Chips = [new("Akutt", MapPanelChipKind.Urgent), new(need.Status.Label(), MapPanelChipKind.Info)],
            Overview = [new("Frist", deadline), new("Status", need.Status.Label())],
            Description = need.Beskrivelse,
            Status = [new("Prioritet", need.Prioritet.Label()), new("Status", need.Status.Label()), new("Frist", deadline)],
            Location = need.Location,
            LinkUrl = Url.Action(nameof(Dashboard)) + "#behov-" + need.BehovID,
            LinkText = "Åpne behovet",
            Hint = "Akutt behov – kontakt stedet så raskt som mulig."
        });
        return new KartMarkor(need.Location, icon, $"Akutt behov: {need.Stedsnavn}", panel, Akutt: true);
    }

    private async Task<KartMarkor> IncidentMarkerAsync(Hendelse incident)
    {
        const string iconPath = "~/images/hendelse-varsel.svg";
        var icon = Url.Content(iconPath);
        var location = incident.Location!.Value;
        var canOpenWorkspace = User.IsInRole(AppRoles.DispatchTeam) || User.IsInRole(AppRoles.Kriseledelse);
        var statusLabel = incident.Status.Label();
        var priority = $"{incident.Prioritet.Label()} prioritet";
        var panel = await panelRenderer.RenderAsync(ControllerContext, new MapPanelViewModel
        {
            Kicker = "Hendelse",
            Title = incident.Navn,
            IconUrl = icon,
            IsUrgent = true,
            Place = incident.Område,
            Chips = [new(statusLabel, MapPanelChipKind.Urgent), new(priority, MapPanelChipKind.Info)],
            Overview =
            [
                new("Status", statusLabel),
                new("Prioritet", priority),
                new("Startet", incident.Starttidspunkt.ToString("dd.MM.yyyy HH:mm") + " UTC")
            ],
            Description = incident.Beskrivelse,
            Status = [new("Status", statusLabel), new("Prioritet", priority)],
            Location = location,
            LinkUrl = (canOpenWorkspace
                ? Url.Action("Arbeidsrom", "Hendelse", new { id = incident.HendelseID })
                : Url.Action("Index", "Behov")) ?? "#",
            LinkText = canOpenWorkspace ? "Åpne hendelsen" : string.Empty,
            Hint = "Hendelse – følg opp i arbeidsrommet."
        });
        return new KartMarkor(location, icon, $"Hendelse: {incident.Navn}", panel, Hendelse: true);
    }

    private async Task<RessursSkjemaViewModel> NewResourceFormAsync()
    {
        var actorId = ResourcePermissions.BrukerId(User);
        var owner = actorId is null ? null : await users.FindAsync(actorId.Value);
        return new RessursSkjemaViewModel
        {
            Kontaktperson = owner?.FulltNavn ?? string.Empty,
            Kontakttelefon = owner?.PhoneNumber ?? string.Empty
        };
    }

    /// <summary>
    /// Regler som må slå opp i databasen, og som derfor ikke kan ligge som attributter på modellen:
    /// at ressurstypen finnes (eller er en ny type som skal opprettes), og stedsnavnet for punktet.
    /// Resten av valideringen ligger som attributter og i <see cref="RessursSkjemaViewModel.Validate"/>.
    /// </summary>
    private async Task ResolveResourceFormAsync(RessursSkjemaViewModel model)
    {
        model.Stedsnavn = string.Empty;
        if (model.Ressurstype == RessursSkjemaViewModel.AnnenType)
        {
            if (ModelState.GetValidationState(nameof(model.NyRessurstype)) != Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid)
                model.Ressurstype = model.NyRessurstype!.Trim();
        }
        else if (!await resources.TypeExistsAsync(model.Ressurstype))
        {
            ModelState.AddModelError(nameof(model.Ressurstype), "Velg en gyldig ressurstype");
        }
        if (model.Location is { IsValid: true } point)
            model.Stedsnavn = await geocoder.ReverseAsync(point, HttpContext.RequestAborted);
    }

    private async Task<DataPageViewModel> BuildDataModelAsync(string? type, string? query, bool mine, bool eligible, string? city)
    {
        var now = DateTime.UtcNow;
        var filter = ResourceFilter.For(User, type, query, city, mine, eligible);
        var cityScope = filter with { Type = null, Query = null, City = null, Eligible = AppRoles.DispatchOnly(User) };
        ViewBag.Ressurstyper = await resources.ListTypeNamesAsync();
        var filtered = await resources.LoadAsync(filter, now);
        var typeScope = await resources.LoadAsync(filter with { Type = null }, now);
        var log = await resources.ListActivityAsync(filtered.Select(r => r.RessursID).ToList(), ResourceActivityLookup);
        return new DataPageViewModel
        {
            Cities = ResourceCity.Aggregate(await resources.LoadAsync(cityScope, now)),
            Ressurser = filtered,
            TypeCounts = typeScope.GroupBy(r => r.Ressurstype?.Navn ?? UnknownType).ToDictionary(g => g.Key, g => g.Count()),
            Activity = log.GroupBy(l => l.ResourceId).ToDictionary(g => g.Key,
                g => (IReadOnlyList<ResourceActivity>)g.Take(ResourceActivityPerResource)
                    .Select(l => new ResourceActivity(l.Action, l.Description, l.Time)).ToList())
        };
    }
}
