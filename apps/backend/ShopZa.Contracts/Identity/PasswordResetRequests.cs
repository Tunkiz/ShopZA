using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShopZa.Contracts.Identity;

public sealed record ChangePasswordRequest(
    [Required, StringLength(128, MinimumLength = 1)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 1)] string NewPassword);

public sealed record ForgotPasswordRequest(
    [Required, EmailAddress, StringLength(256)] string Email);

public sealed record ResetPasswordRequest(
    [property: JsonConverter(typeof(ResetPasswordUserIdConverter))]
    [Required] Guid? UserId,
    [Required, StringLength(2000, MinimumLength = 1)] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public sealed class ResetPasswordUserIdConverter : JsonConverter<Guid?>
{
    public override Guid? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.String &&
            (Guid.TryParseExact(reader.GetString(), "N", out var id) ||
             Guid.TryParseExact(reader.GetString(), "D", out id)))
            return id;
        throw new JsonException("Invalid user ID.");
    }

    public override void Write(Utf8JsonWriter writer, Guid? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteStringValue(value.Value);
    }
}
