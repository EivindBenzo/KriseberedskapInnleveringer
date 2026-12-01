using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using HeimevernetInnlevering1.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Controllers;

/// <summary>Role-scoped lookup for operational records without exposing another actor's data.</summary>
[Authorize(Roles = AppRoles.Any)]
public sealed class SearchController(ISearchRepository search) : Controller
{
    private const int ResultLimit = 12;

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] OperationalSearchRequest request)
    {
        var query = (request.Q ?? string.Empty).Trim();
        if (!ModelState.IsValid)
            return View(new OperationalSearchViewModel { Query = query });
        if (query.Length == 0)
            return View(new OperationalSearchViewModel());

        var userId = ResourcePermissions.BrukerId(User);
        var dispatchOrLeadership = User.IsInRole(AppRoles.DispatchTeam) || User.IsInRole(AppRoles.Kriseledelse);
        var provider = User.IsInRole(AppRoles.Ressursleverandor);
        var publicActor = User.IsInRole(AppRoles.OffentligAktor);
        var results = new List<OperationalSearchResult>();

        if (dispatchOrLeadership || provider)
        {
            // Dispatch og kriseledelse ser alle ressurser, en leverandør bare sine egne.
            var resources = await search.SearchResourcesAsync(query, dispatchOrLeadership ? null : userId, ResultLimit);
            results.AddRange(resources.Select(r => new OperationalSearchResult(
                "Ressurs", r.Navn, $"{r.Ressurstype!.Navn} · {r.Stedsnavn}", r.Status.Label(),
                Url.Action("Map", "Home", new { focus = r.RessursID })!)));
        }

        if (dispatchOrLeadership || publicActor)
        {
            // Dispatch og kriseledelse ser alle behov, en offentlig aktør bare sine egne.
            var needs = await search.SearchNeedsAsync(query, dispatchOrLeadership ? null : userId, ResultLimit);
            results.AddRange(needs.Select(b => new OperationalSearchResult(
                "Behov", b.Behovstype!.Navn, $"{b.Stedsnavn} · {b.Beskrivelse}", b.Status.Label(),
                Url.Action("Dashboard", "Home") + "#behov-" + b.BehovID)));
        }

        return View(new OperationalSearchViewModel
        {
            Query = query,
            Results = results.Take(ResultLimit).ToList()
        });
    }
}
