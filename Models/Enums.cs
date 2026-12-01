using System.Reflection;

namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Knytter en enum-verdi til teksten som ligger lagret i databasen og (valgfritt) teksten brukeren ser.
/// Databasekolonnene er VARCHAR med CHECK-constraints, så verdiene her må være identiske med dem i databasen.
/// Uten <paramref name="label"/> brukes databaseverdien med stor forbokstav som visningstekst.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class DbValueAttribute(string value, string? label = null) : Attribute
{
    public string Value { get; } = value;
    public string? Label { get; } = label;
}

/// <summary>Leser <see cref="DbValueAttribute"/> én gang per enum-type og husker resultatet.</summary>
public static class EnumMetadata<TEnum> where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, (string Db, string Label)> ByValue = typeof(TEnum)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .ToDictionary(
            f => (TEnum)f.GetValue(null)!,
            f =>
            {
                var attribute = f.GetCustomAttribute<DbValueAttribute>()
                    ?? throw new InvalidOperationException($"{typeof(TEnum).Name}.{f.Name} mangler [DbValue].");
                return (attribute.Value, attribute.Label ?? Capitalize(attribute.Value));
            });

    private static readonly Dictionary<string, TEnum> ByDb =
        ByValue.ToDictionary(pair => pair.Value.Db, pair => pair.Key, StringComparer.Ordinal);

    /// <summary>Alle verdiene i deklarasjonsrekkefølge.</summary>
    public static IReadOnlyList<TEnum> All { get; } = Enum.GetValues<TEnum>();

    public static string ToDb(TEnum value) => ByValue[value].Db;
    public static string Label(TEnum value) => ByValue[value].Label;

    /// <summary>Unknown database text becomes the enum's <c>Other</c> member when it has one, otherwise it is an error.</summary>
    public static TEnum FromDb(string value) =>
        ByDb.TryGetValue(value, out var result)
            ? result
            : Enum.TryParse<TEnum>("Other", out var fallback)
                ? fallback
                : throw new InvalidOperationException($"«{value}» er ikke en gyldig {typeof(TEnum).Name}.");

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

/// <summary>Kortformer for å hente databaseverdi og visningstekst fra en enum-verdi.</summary>
public static class EnumExtensions
{
    public static string DbValue<TEnum>(this TEnum value) where TEnum : struct, Enum => EnumMetadata<TEnum>.ToDb(value);
    public static string Label<TEnum>(this TEnum value) where TEnum : struct, Enum => EnumMetadata<TEnum>.Label(value);
    public static string Label<TEnum>(this TEnum? value) where TEnum : struct, Enum =>
        value is { } known ? EnumMetadata<TEnum>.Label(known) : "Ukjent";
}

public enum IncidentStatus
{
    [DbValue("planlagt")] Planned,
    [DbValue("aktiv", "Pågår")] Active,
    [DbValue("avsluttet")] Ended
}

public enum IncidentPriority
{
    [DbValue("lav")] Low,
    [DbValue("medium")] Medium,
    [DbValue("høy")] High
}

public enum NeedStatus
{
    [DbValue("ny")] New,
    [DbValue("vurderes")] UnderReview,
    [DbValue("tildelt")] Assigned,
    [DbValue("løst")] Resolved
}

public enum NeedPriority
{
    [DbValue("akutt")] Urgent,
    [DbValue("planlagt")] Planned
}

public enum ResourceStatus
{
    [DbValue("venter på verifisering")] PendingVerification,
    [DbValue("tilgjengelig")] Available,
    [DbValue("forespurt")] Requested,
    [DbValue("tildelt")] Assigned,
    [DbValue("i bruk")] InUse,
    [DbValue("returnert")] Returned,
    [DbValue("utilgjengelig")] Unavailable,
    [DbValue("avvist")] Rejected
}

public enum RequestResponse
{
    [DbValue("venter")] Pending,
    [DbValue("godtatt")] Accepted,
    [DbValue("avslått")] Declined,
    /// <summary>Dispatch trakk forespørselen tilbake før tildeling.</summary>
    [DbValue("avbrutt")] Cancelled
}

/// <summary>Stegene i en tildeling, i den rekkefølgen de må gjennomføres.</summary>
public enum AssignmentProgress
{
    [DbValue("bekreftet")] Confirmed,
    [DbValue("på vei")] EnRoute,
    [DbValue("fremme")] Arrived,
    [DbValue("fullført")] Completed
}

public enum VerificationResult
{
    [DbValue("godkjent")] Approved,
    [DbValue("avvist")] Rejected
}

/// <summary>Handlingene som skrives til Hendelseslogg. Label er teksten i aktivitetslister og varsler.</summary>
public enum AuditAction
{
    [DbValue("RessursRegistrert", "Ressurs registrert")] ResourceRegistered,
    [DbValue("RessursGodkjent", "Ressurs godkjent")] ResourceApproved,
    [DbValue("RessursAvvist", "Ressurs avvist")] ResourceRejected,
    [DbValue("RessursEndret", "Ressurs endret")] ResourceChanged,
    [DbValue("RessursSlettet", "Ressurs slettet")] ResourceDeleted,
    [DbValue("TilgjengelighetEndret", "Tilgjengelighet endret")] AvailabilityChanged,
    [DbValue("ForespørselSendt", "Forespørsel sendt")] RequestSent,
    [DbValue("ForespørselGodtatt", "Forespørsel godtatt")] RequestAccepted,
    [DbValue("ForespørselAvslått", "Forespørsel avslått")] RequestDeclined,
    [DbValue("ForespørselAvbrutt", "Forespørsel avbrutt")] RequestCancelled,
    [DbValue("Tildelt", "Tildelt")] Assigned,
    [DbValue("FremdriftPåVei", "Fremdrift på vei")] ProgressEnRoute,
    [DbValue("FremdriftFremme", "Fremdrift fremme")] ProgressArrived,
    [DbValue("FremdriftFullført", "Fremdrift fullført")] ProgressCompleted,
    [DbValue("BehovRegistrert", "Behov registrert")] NeedRegistered,
    [DbValue("BehovStatus", "Behovsstatus endret")] NeedStatusChanged,
    [DbValue("BehovPrioritet", "Behovsprioritet endret")] NeedPriorityChanged,
    [DbValue("HendelseOpprettet", "Hendelse opprettet")] IncidentCreated,
    [DbValue("HendelsePrioritet", "Hendelsesprioritet endret")] IncidentPriorityChanged,
    [DbValue("HendelseStatus", "Hendelsesstatus endret")] IncidentStatusChanged,
    [DbValue("HendelseAvsluttet", "Hendelse avsluttet")] IncidentEnded,
    [DbValue("RessurstypeOpprettet", "Ressurstype opprettet")] ResourceTypeCreated,
    [DbValue("BehovstypeOpprettet", "Behovstype opprettet")] NeedTypeCreated,
    [DbValue("OperativBeslutning", "Operativ beslutning")] OperationalDecision,
    [DbValue("DemodataOpprettet", "Demodata opprettet")] DemoDataCreated,
    [DbValue("DemodataUtvidelse1", "Demodata opprettet")] DemoDataExtension1,
    [DbValue("DemodataUtvidelse22", "Demodata opprettet")] DemoDataExtension22,
    [DbValue("DemodataUtvidelse28", "Demodata opprettet")] DemoDataExtension28,
    /// <summary>Used when an older database row holds an action text this version does not know, so reading it does not fail.</summary>
    [DbValue("Annet", "Annen handling")] Other
}
