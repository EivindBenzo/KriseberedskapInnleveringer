using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using HeimevernetInnlevering1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HeimevernetInnlevering1.Controllers;

/// <summary>Offentlige aktører melder behov. Skjemaet har et kart der brukeren klikker inn hvor behovet er.</summary>
[Authorize(Roles = AppRoles.OffentligAktor)]
public class BehovController(
    INeedRepository needs,
    IIncidentRepository incidents,
    IUserRepository users,
    WorkflowService workflow,
    IPlaceGeocoder geocoder,
    Stedssok stedssok) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Registrer()
    {
        await FyllValgAsync();
        var model = new BehovSkjemaViewModel();
        await BindAccountContactAsync(model);
        ByggKart(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrer(BehovSkjemaViewModel model)
    {
        await BindAccountContactAsync(model);
        // Stedsnavnet kommer fra serveren, ikke fra nettleseren.
        if (model.Location is { IsValid: true } point)
            model.Stedsnavn = await geocoder.ReverseAsync(point, HttpContext.RequestAborted);

        if (ModelState.IsValid)
        {
            try
            {
                await workflow.CreateNeedAsync(model, User);
                TempData["WorkflowSuccess"] = $"Behovet ved {model.Stedsnavn} er meldt inn.";
                return RedirectToAction("Dashboard", "Home");
            }
            catch (WorkflowException exception)
            {
                ModelState.AddModelError("", exception.Message);
            }
        }
        await FyllValgAsync();
        ByggKart(model);
        return View(model);
    }

    /// <summary>
    /// Kartet i skjemaet: starter over Innlandet (eller over punktet som allerede er valgt),
    /// og et klikk i kartet fyller ut feltene needLat og needLng.
    /// </summary>
    private void ByggKart(BehovSkjemaViewModel model)
    {
        var selected = model.Location is { IsValid: true } point ? point : (Coordinate?)null;
        var view = selected is { } chosen
            ? new KartVisning(chosen, KartVisning.SelectedPointZoom)
            : new KartVisning(KartVisning.InnlandetCenter, KartVisning.RegionZoom);
        ViewBag.Kart = view with { Plassering = new KartPlassering("needLat", "needLng", "needPlace", selected) };
    }

    [HttpGet]
    public async Task<IActionResult> Sok(string? q)
    {
        var treff = await stedssok.SøkAsync(q, HttpContext.RequestAborted);
        return Json(treff.Select(t => new { Lat = t.Location.Latitude, Lng = t.Location.Longitude, t.Label }));
    }

    private async Task FyllValgAsync()
    {
        ViewBag.Behovstyper = await needs.ListTypesAsync();
        ViewBag.Hendelser = new SelectList(await incidents.ListActiveAsync(),
            nameof(Hendelse.HendelseID), nameof(Hendelse.Navn));
    }

    private async Task BindAccountContactAsync(BehovSkjemaViewModel model)
    {
        var actorId = ResourcePermissions.BrukerId(User);
        if (actorId is null) return;
        var user = await users.FindAsync(actorId.Value);
        if (user is null) return;
        model.Kontaktperson = user.FulltNavn;
        model.Kontakttelefon = user.PhoneNumber ?? string.Empty;
    }
}
