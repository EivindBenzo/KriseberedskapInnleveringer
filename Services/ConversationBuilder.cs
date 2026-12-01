using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.ViewModels;

namespace HeimevernetInnlevering1.Services;

/// <summary>Builds inbox threads (direct conversations and group chats) from raw messages.</summary>
public class ConversationBuilder
{
    /// <summary>Max number of newest messages loaded per user, to keep the inbox fast.</summary>
    public const int MaxMessagesLoaded = 1500;

    /// <summary>Max characters of the last message shown as thread preview.</summary>
    public const int PreviewLength = 110;

    /// <summary>Max number of name parts used for initials (first and last name).</summary>
    public const int InitialsLength = 2;

    public const string GroupPrefix = "Gruppechat: ";
    public const string ParticipantMarker = "\n\nDeltakere: ";
    public const string ReplyPrefix = "SV: ";
    private const string GroupKeyPrefix = "g|";
    private const string DirectKeyPrefix = "d|";
    private const string UnknownUser = "Ukjent bruker";
    private const string DefaultSubject = "Melding";
    private const string DefaultRoleLabel = "Kontakt";
    private const string GroupRoleClass = "gruppe";
    private const string GroupInitials = "G";
    private const string MyPreviewPrefix = "Du: ";
    private const string Ellipsis = "…";
    private const string ParticipantSeparator = ", ";

    public static string DirectKey(int userId) => DirectKeyPrefix + userId;

    public IReadOnlyList<MessageThread> Build(int me, IReadOnlyList<Melding> messages, IReadOnlyList<Bruker> users,
        IReadOnlyDictionary<int, string> roleOf, ISet<long> unreadIds, int? with)
    {
        var byId = users.ToDictionary(user => user.Id);
        var byName = users.GroupBy(user => user.FulltNavn).ToDictionary(g => g.Key, g => g.First().Id);
        var myName = byId.TryGetValue(me, out var self) ? self.FulltNavn : "";

        var buckets = new Dictionary<string, List<(Melding M, string Subject, string Body)>>();
        var groupInfo = new Dictionary<string, (string Title, List<string> Names)>();
        var seen = new HashSet<string>();
        foreach (var m in messages)
        {
            if (m.Emne.StartsWith(GroupPrefix, StringComparison.Ordinal))
            {
                var cut = m.Innhold.LastIndexOf(ParticipantMarker, StringComparison.Ordinal);
                var body = cut >= 0 ? m.Innhold[..cut] : m.Innhold;
                var names = cut >= 0
                    ? m.Innhold[(cut + ParticipantMarker.Length)..].Split(ParticipantSeparator, StringSplitOptions.RemoveEmptyEntries).ToList()
                    : [m.SendtAv?.FulltNavn ?? "", m.Mottaker?.FulltNavn ?? ""];
                var title = m.Emne[GroupPrefix.Length..];
                if (!names.Contains(m.SendtAv?.FulltNavn ?? "")) names.Add(m.SendtAv?.FulltNavn ?? "");
                var key = GroupKeyPrefix + title + "|" + string.Join(",", names.OrderBy(n => n, StringComparer.Ordinal));
                // The same group message is stored once per recipient; deduplicate on sender, content and send time (whole seconds).
                if (!seen.Add($"{key}|{m.SendtAvID}|{m.Innhold}|{m.Sendt.Ticks / TimeSpan.TicksPerSecond}")) continue;
                groupInfo[key] = (title, names);
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = [];
                list.Add((m, "", body));
            }
            else
            {
                var other = m.SendtAvID == me ? m.MottakerID : m.SendtAvID;
                var key = DirectKey(other);
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = [];
                list.Add((m, m.Emne, m.Innhold));
            }
        }

        var threads = new List<MessageThread>();
        foreach (var (key, list) in buckets)
        {
            var msgs = list.Select(x => new ThreadMessage(x.M.SendtAvID, x.M.SendtAv?.FulltNavn ?? UnknownUser, x.M.SendtAvID == me,
                x.Subject, x.Body, x.M.Sendt)).ToList();
            var last = list[^1];
            var unreadCount = list.Count(x => unreadIds.Contains(x.M.MeldingID));
            var preview = (last.M.SendtAvID == me ? MyPreviewPrefix : "") + last.Body.Replace("\n", " ");
            if (preview.Length > PreviewLength) preview = preview[..PreviewLength] + Ellipsis;
            if (key.StartsWith(GroupKeyPrefix, StringComparison.Ordinal))
            {
                var info = groupInfo[key];
                var ids = info.Names.Where(n => n != myName).Where(byName.ContainsKey).Select(n => byName[n]).ToList();
                threads.Add(new MessageThread(key, true, info.Title, $"Gruppechat · {info.Names.Count} deltakere", GroupRoleClass, GroupInitials,
                    ids, info.Names.OrderBy(n => n).ToList(), info.Title, unreadCount, last.M.Sendt, preview, msgs));
            }
            else
            {
                var otherId = int.Parse(key[DirectKeyPrefix.Length..]);
                var name = byId.TryGetValue(otherId, out var o) ? o.FulltNavn : UnknownUser;
                var role = roleOf.GetValueOrDefault(otherId, "");
                var subj = list.Select(x => x.Subject).LastOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "";
                while (subj.StartsWith(ReplyPrefix, StringComparison.Ordinal)) subj = subj[ReplyPrefix.Length..];
                threads.Add(new MessageThread(key, false, name, RoleLabel(role), RoleClass(role),
                    Initials(name), [otherId], [name], string.IsNullOrWhiteSpace(subj) ? DefaultSubject : subj, unreadCount, last.M.Sendt, preview, msgs));
            }
        }

        if (with is int partner && partner != me && byId.TryGetValue(partner, out var contact) && !threads.Any(t => t.Key == DirectKey(partner)))
        {
            var role = roleOf.GetValueOrDefault(partner, "");
            threads.Add(new MessageThread(DirectKey(partner), false, contact.FulltNavn, RoleLabel(role), RoleClass(role),
                Initials(contact.FulltNavn), [partner], [contact.FulltNavn], DefaultSubject, 0, DateTime.UtcNow, "", []));
        }
        return threads.OrderByDescending(t => t.LastAtUtc).ToList();
    }

    private static string RoleLabel(string role) => string.IsNullOrEmpty(role) ? DefaultRoleLabel : AppRoles.Label(role);

    private static string RoleClass(string role) => role == AppRoles.Kriseledelse ? "krise"
        : role == AppRoles.Ressursleverandor ? "leverandor"
        : role == AppRoles.DispatchTeam ? "dispatch" : "annen";

    private static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(InitialsLength).Select(d => char.ToUpperInvariant(d[0])));
}
