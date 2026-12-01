using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using HeimevernetInnlevering1.Services;
using HeimevernetInnlevering1.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HeimevernetInnlevering1.Controllers;

[Authorize(Roles = AppRoles.Any)]
public class MessagesController(IMessageRepository messages, ConversationBuilder conversations) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Inbox(int? with)
    {
        var actorId = ResourcePermissions.BrukerId(User);
        if (actorId is null) return Forbid();
        var me = actorId.Value;

        var unreadIds = await messages.MarkUnreadAsReadAsync(me);
        var entities = await messages.GetConversationMessagesAsync(me, ConversationBuilder.MaxMessagesLoaded);
        var users = await messages.GetUsersAsync();
        var roleOf = await messages.GetRoleByUserIdAsync();

        var ordered = conversations.Build(me, entities, users, roleOf, unreadIds, with).ToList();
        if (with is int w) ViewBag.OpenIndex = ordered.FindIndex(t => t.Key == ConversationBuilder.DirectKey(w));
        return View(new InboxViewModel { Threads = ordered });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(SendMessageRequest request)
    {
        var senderId = ResourcePermissions.BrukerId(User);
        if (senderId is null) return Forbid();
        if (request.RecipientId == senderId) return BadRequest("Du kan ikke sende en melding til deg selv.");
        if (!await messages.UserExistsAsync(request.RecipientId)) return NotFound();
        var back = Url.IsLocalUrl(request.ReturnUrl) ? request.ReturnUrl! : Url.Action("Contacts", "Home")!;
        if (!ModelState.IsValid)
        {
            TempData["MessageError"] = "Skriv et emne og en melding på maksimalt 2 000 tegn.";
            return LocalRedirect(back);
        }

        await messages.AddMessagesAsync([new Melding
        {
            SendtAvID = senderId.Value,
            MottakerID = request.RecipientId,
            Emne = request.Subject.Trim(),
            Innhold = request.Body.Trim()
        }]);
        TempData["MessageSuccess"] = "Meldingen er sendt.";
        return LocalRedirect(back);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendGroup(SendGroupMessageRequest request)
    {
        var senderId = ResourcePermissions.BrukerId(User);
        if (senderId is null) return Forbid();
        var back = Url.IsLocalUrl(request.ReturnUrl) ? request.ReturnUrl! : Url.Action("Contacts", "Home")!;
        var ids = request.RecipientIds.Where(id => id != senderId).Distinct().ToList();
        var members = await messages.GetUsersByIdsAsync(ids);
        if (!ModelState.IsValid || members.Count < SendGroupMessageRequest.MinRecipients)
        {
            TempData["MessageError"] = "Velg minst to personer og skriv et emne og en melding.";
            return LocalRedirect(back);
        }

        var senderName = (await messages.GetUserAsync(senderId.Value))!.FulltNavn;
        var participants = string.Join(", ", members.Select(member => member.FulltNavn).Append(senderName).OrderBy(n => n, StringComparer.Ordinal));
        var content = request.Body.Trim() + ConversationBuilder.ParticipantMarker + participants;
        if (content.Length > SendGroupMessageRequest.StoredContentMaxLength)
        {
            // The participant list is stored inside the message text, so a long list shrinks the room left for the body.
            TempData["MessageError"] = "Meldingen og deltakerlisten er for lang. Korte ned meldingen eller velg færre mottakere.";
            return LocalRedirect(back);
        }
        await messages.AddMessagesAsync(members.Select(member => new Melding
        {
            SendtAvID = senderId.Value,
            MottakerID = member.Id,
            Emne = ConversationBuilder.GroupPrefix + request.Subject.Trim(),
            Innhold = content
        }).ToList());
        TempData["MessageSuccess"] = $"Gruppemeldingen er sendt til {members.Count} personer.";
        return LocalRedirect(back);
    }
}
