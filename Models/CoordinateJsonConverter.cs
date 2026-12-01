using System.Text.Json;
using System.Text.Json.Serialization;

namespace HeimevernetInnlevering1.Models;

/// <summary>
/// Skriver et punkt som <c>{"lat": 58.1, "lng": 7.9}</c>, formatet Leaflet i wwwroot/js/kart.js allerede bruker.
/// Gjør at kartmodellene kan bruke <see cref="Coordinate"/> uten at JavaScript må vite om C#-navnene.
/// </summary>
public sealed class CoordinateJsonConverter : JsonConverter<Coordinate>
{
    public override Coordinate Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        double latitude = 0, longitude = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString();
            reader.Read();
            if (name == "lat") latitude = reader.GetDouble();
            else if (name == "lng") longitude = reader.GetDouble();
        }
        return new Coordinate(latitude, longitude);
    }

    public override void Write(Utf8JsonWriter writer, Coordinate value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("lat", value.Latitude);
        writer.WriteNumber("lng", value.Longitude);
        writer.WriteEndObject();
    }
}
