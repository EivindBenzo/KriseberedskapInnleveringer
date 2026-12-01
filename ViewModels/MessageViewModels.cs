using System.ComponentModel.DataAnnotations;

namespace HeimevernetInnlevering1.ViewModels;

public sealed record InboxMessageEntry(long Id, int SenderId, string SenderName, string SenderRole, string Subject, string Body, DateTime SentAtUtc, bool IsUnread);

public sealed record ThreadMessage(int SenderId, string SenderName, bool Mine, string Subject, string Body, DateTime SentAtUtc);

public sealed record MessageThread(string Key, bool IsGroup, string Title, string Subtitle, string RoleClass, string Initials,
    IReadOnlyList<int> OtherIds, IReadOnlyList<string> Names, string ReplySubject, int Unread, DateTime LastAtUtc, string Preview,
    IReadOnlyList<ThreadMessage> Messages);

public sealed class InboxViewModel
{
    public IReadOnlyList<InboxMessageEntry> Messages { get; init; } = [];
    public IReadOnlyList<MessageThread> Threads { get; init; } = [];
}

/// <summary>Direct message posted from the contact dialogs and inbox reply form.</summary>
public sealed class SendMessageRequest
{
    public const int SubjectMaxLength = 150;
    public const int BodyMaxLength = 2000;

    public int RecipientId { get; init; }

    [Required, StringLength(SubjectMaxLength)]
    public string Subject { get; init; } = "";

    [Required, StringLength(BodyMaxLength)]
    public string Body { get; init; } = "";

    public string? ReturnUrl { get; init; }
}

/// <summary>Group message to at least two recipients (the sender is added as a participant).</summary>
public sealed class SendGroupMessageRequest
{
    public const int MinRecipients = 2;
    public const int StoredSubjectMaxLength = 150; // database column size
    public const int StoredContentMaxLength = 2000; // database column size
    // The stored subject is "Gruppechat: " + subject, so the prefix length is taken off the limit.
    public const int SubjectMaxLength = StoredSubjectMaxLength - 12;
    public const int BodyMaxLength = StoredContentMaxLength;

    [MinLength(MinRecipients)]
    public int[] RecipientIds { get; init; } = [];

    [Required, StringLength(SubjectMaxLength)]
    public string Subject { get; init; } = "";

    [Required, StringLength(BodyMaxLength)]
    public string Body { get; init; } = "";

    public string? ReturnUrl { get; init; }
}
