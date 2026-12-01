using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Services;
using HeimevernetInnlevering1.Services.Overview;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Controllers;

public class AccountController(UserManager<Bruker> users, SignInManager<Bruker> signIn, ShellService shell,
    IProfileService profileService) : Controller
{
    private const string LoginError = "Kunne ikke logge inn. Kontroller opplysningene eller prøv igjen senere.";

    /// <summary>Største profilbilde som godtas (tegn i base64-teksten, omtrent 150 kB).</summary>
    private const int MaxAvatarLength = 200_000;

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await users.FindByEmailAsync(model.Email.Trim());
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, LoginError);
            return View(model);
        }

        var result = await signIn.PasswordSignInAsync(user, model.Password, isPersistent: false, lockoutOnFailure: true);
        if (result.RequiresTwoFactor)
        {
            // The app has no second-step page, so an account with two-factor enabled must not be signed in by password alone.
            ModelState.AddModelError(string.Empty, "Kontoen krever tofaktorautentisering, som ikke er støttet ennå. Kontakt en administrator.");
            return View(model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, LoginError);
            return View(model);
        }

        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToAction("Dashboard", "Home");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (ModelState.IsValid && !AppRoles.SelfService.Contains(model.Role))
            ModelState.AddModelError(nameof(model.Role), "Velg en gyldig kontotype.");
        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim();
        var user = new Bruker
        {
            UserName = email, Email = email, Fornavn = model.Fornavn.Trim(), Etternavn = model.Etternavn.Trim(),
            PhoneNumber = model.Telefon.Trim(),
            Organisasjon = string.IsNullOrWhiteSpace(model.Organisasjon) ? null : model.Organisasjon.Trim()
        };
        var result = await users.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(user, model.Role);
            if (result.Succeeded)
            {
                TempData["AccountMessage"] = "Kontoen er opprettet. Du kan nå logge inn.";
                return RedirectToAction(nameof(Login));
            }
            await users.DeleteAsync(user);
        }
        ModelState.AddModelError(string.Empty, "Kunne ikke opprette kontoen. Kontroller opplysningene og passordkravene, eller prøv å logge inn.");
        return View(model);
    }

    /// <summary>Profilsiden. Selve oversikten per rolle bygges av <see cref="IProfileService"/>.</summary>
    [Authorize, HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        var roles = (await users.GetRolesAsync(user)).Where(AppRoles.All.Contains).ToList();
        var hasAvatar = await users.GetAuthenticationTokenAsync(user, AvatarProvider, AvatarToken) is not null;
        var savedShift = await users.GetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.VaktToken);
        var shiftStatus = savedShift is not null && ShellService.Vaktstatuser.Any(s => s.Verdi == savedShift) ? savedShift : "pa";
        var choices = ShellService.LesValg(await users.GetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.VarselToken));

        return View(await profileService.BuildAsync(user, roles, Url, hasAvatar, shiftStatus, choices));
    }

    // «Lagre endringer» på profilsiden: varselvalgene styrer hva bjellen viser (ShellService), og vaktstatus lagres på kontoen.
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePreferences(string[]? varsel, string? vakt)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        await users.SetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.VarselToken, ShellService.SkrivValg(varsel ?? []));
        if (vakt is not null && ShellService.Vaktstatuser.Any(s => s.Verdi == vakt))
            await users.SetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.VaktToken, vakt);
        TempData["ProfileMessage"] = "Endringene er lagret.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(ProfileEditModel model)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        if (!ModelState.IsValid)
        {
            TempData["ProfileError"] = "Kontroller opplysningene: navn og et gyldig telefonnummer må oppgis.";
            return RedirectToAction(nameof(Profile));
        }
        user.Fornavn = model.Fornavn.Trim();
        user.Etternavn = model.Etternavn.Trim();
        user.PhoneNumber = model.Telefon.Trim();
        user.Organisasjon = string.IsNullOrWhiteSpace(model.Organisasjon) ? null : model.Organisasjon.Trim();
        var result = await users.UpdateAsync(user);
        if (result.Succeeded) TempData["ProfileMessage"] = "Opplysningene dine er oppdatert.";
        else TempData["ProfileError"] = "Kunne ikke lagre endringene. Prøv igjen.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordModel model)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        if (!ModelState.IsValid)
        {
            TempData["ProfileError"] = "Passordet må være minst 12 tegn, og de to nye passordene må være like.";
            return RedirectToAction(nameof(Profile));
        }
        var result = await users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (result.Succeeded)
        {
            await signIn.RefreshSignInAsync(user);
            TempData["ProfileMessage"] = "Passordet er byttet.";
        }
        else TempData["ProfileError"] = "Kunne ikke bytte passord. Kontroller det nåværende passordet og passordkravene.";
        return RedirectToAction(nameof(Profile));
    }

    // Profilbildet lagres som et lite JPEG-bilde (nettleseren skalerer det ned) i Identity sin tokentabell.
    private const string AvatarProvider = "Profil";
    private const string AvatarToken = "Profilbilde";
    private const string JpegPrefix = "data:image/jpeg;base64,";

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAvatar(string? bilde)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        if (bilde is not null && bilde.StartsWith(JpegPrefix, StringComparison.Ordinal) && bilde.Length < MaxAvatarLength
            && IsJpeg(bilde[JpegPrefix.Length..]))
        {
            await users.SetAuthenticationTokenAsync(user, AvatarProvider, AvatarToken, bilde);
            TempData["ProfileMessage"] = "Profilbildet er oppdatert.";
        }
        else TempData["ProfileError"] = "Bildet kunne ikke brukes. Velg et vanlig bilde (JPEG, PNG eller WebP).";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAvatar()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        await users.RemoveAuthenticationTokenAsync(user, AvatarProvider, AvatarToken);
        TempData["ProfileMessage"] = "Profilbildet er fjernet.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Avatar()
    {
        var user = await users.GetUserAsync(User);
        var data = user is null ? null : await users.GetAuthenticationTokenAsync(user, AvatarProvider, AvatarToken);
        if (data is null || !data.StartsWith(JpegPrefix, StringComparison.Ordinal)) return NotFound();
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(Convert.FromBase64String(data[JpegPrefix.Length..]), "image/jpeg");
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationsSeen()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var modell = await shell.HentAsync(User);
        await users.SetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.SettToken, string.Join('\n', modell.Nøkler));
        return NoContent();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationSeen(string key)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var modell = await shell.HentAsync(User);
        if (!modell.Nøkler.Contains(key)) return NoContent();
        var sett = (await users.GetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.SettToken) ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        sett.Add(key);
        await users.SetAuthenticationTokenAsync(user, ShellService.Provider, ShellService.SettToken, string.Join('\n', sett.Where(modell.Nøkler.Contains)));
        return NoContent();
    }

    private static bool IsJpeg(string base64)
    {
        var buffer = new byte[base64.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(base64, buffer, out var written) && written > 3
            && buffer[0] == 0xFF && buffer[1] == 0xD8 && buffer[2] == 0xFF;
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();
}
