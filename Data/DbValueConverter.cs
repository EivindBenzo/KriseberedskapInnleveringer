using HeimevernetInnlevering1.Models;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HeimevernetInnlevering1.Data;

/// <summary>
/// Lagrer en enum som samme tekst databasen alltid har brukt (se <see cref="DbValueAttribute"/>),
/// slik at overgangen til enums ikke krever en migrasjon eller endrer eksisterende data.
/// </summary>
public sealed class DbValueConverter<TEnum>() : ValueConverter<TEnum, string>(
    value => EnumMetadata<TEnum>.ToDb(value),
    text => EnumMetadata<TEnum>.FromDb(text))
    where TEnum : struct, Enum;
