using System.Text.Json;
using EventsWorld.Modules.Audit.Domain;

namespace EventsWorld.UnitTests;

public sealed class AuditPayloadSanitizerTests
{
    [Fact]
    public void SanitizeToJson_ReturnsNull_ForNullOrWhitespace()
    {
        Assert.Null(AuditPayloadSanitizer.SanitizeToJson(null));
        Assert.Null(AuditPayloadSanitizer.SanitizeToJson(string.Empty));
        Assert.Null(AuditPayloadSanitizer.SanitizeToJson("   "));
    }

    [Fact]
    public void SanitizeToJson_RedactsSecretsAndFileKeys_Recursively()
    {
        var payload = new
        {
            password = "SuperSecretPassword1!",
            AccessToken = "tok-123",
            refresh_token = "ref-456",
            ApiKey = "key-789",
            authorization = "Bearer abc.def.ghi",
            cookie = "session=xyz",
            ObjectKey = "vouchers/2027/abc.pdf",
            r2_key = "payment-qr/event-1.png",
            FileKey = "private/file.png",
            SignedUrl = "https://r2.example.com/file?sig=123",
            nested = new
            {
                clientSecret = "nested-secret",
                voucher = new[]
                {
                    new { file_key = "vouchers/item-1.pdf", sizeBytes = 1024 },
                },
            },
        };

        var json = AuditPayloadSanitizer.SanitizeToJson(payload);
        Assert.NotNull(json);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("password").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("accessToken").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("refresh_token").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("apiKey").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("authorization").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("cookie").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("objectKey").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("r2_key").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("fileKey").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, root.GetProperty("signedUrl").GetString());

        var nested = root.GetProperty("nested");
        Assert.Equal(AuditPayloadSanitizer.Redacted, nested.GetProperty("clientSecret").GetString());

        var voucherItem = nested.GetProperty("voucher")[0];
        Assert.Equal(AuditPayloadSanitizer.Redacted, voucherItem.GetProperty("file_key").GetString());
        Assert.Equal(1024, voucherItem.GetProperty("sizeBytes").GetInt32());

        Assert.DoesNotContain("SuperSecretPassword1!", json, StringComparison.Ordinal);
        Assert.DoesNotContain("vouchers/2027/abc.pdf", json, StringComparison.Ordinal);
        Assert.DoesNotContain("payment-qr/event-1.png", json, StringComparison.Ordinal);
        Assert.DoesNotContain("vouchers/item-1.pdf", json, StringComparison.Ordinal);
    }

    [Fact]
    public void SanitizeToJson_PreservesParticipantData_ForEditTraceability()
    {
        var payload = new
        {
            fullName = "Juan Pérez",
            email = "juan.perez@example.com",
            phone = "+591 70012345",
            status = "approved",
            amount = 120.00m,
            answers = new { tshirtSize = "M", dietary = "none" },
        };

        var json = AuditPayloadSanitizer.SanitizeToJson(payload);
        Assert.NotNull(json);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal("Juan Pérez", root.GetProperty("fullName").GetString());
        Assert.Equal("juan.perez@example.com", root.GetProperty("email").GetString());
        Assert.Equal("+591 70012345", root.GetProperty("phone").GetString());
        Assert.Equal("approved", root.GetProperty("status").GetString());
        Assert.Equal(120.00m, root.GetProperty("amount").GetDecimal());
        Assert.Equal("M", root.GetProperty("answers").GetProperty("tshirtSize").GetString());
    }

    [Fact]
    public void SanitizeToJson_MasksJwtAndBearerAndKeyValues_InsideStrings()
    {
        const string fakeJwt = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U";
        var payload = new
        {
            note = $"Header Bearer my-secret-value and jwt {fakeJwt} and token=abc123",
            plainList = new[] { $"password=hunter2", "safe-value" },
        };

        var json = AuditPayloadSanitizer.SanitizeToJson(payload);
        Assert.NotNull(json);

        Assert.DoesNotContain("my-secret-value", json, StringComparison.Ordinal);
        Assert.DoesNotContain(fakeJwt, json, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", json, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", json, StringComparison.Ordinal);
        Assert.Contains(AuditPayloadSanitizer.RedactedToken, json, StringComparison.Ordinal);
        Assert.Contains("safe-value", json, StringComparison.Ordinal);
    }

    [Fact]
    public void SanitizeToJson_SanitizesRawJsonStringInput()
    {
        const string rawJson = """{"email":"ana@example.com","object_key":"vouchers/1.jpg","password":"pw"}""";

        var json = AuditPayloadSanitizer.SanitizeToJson(rawJson);
        Assert.NotNull(json);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal("ana@example.com", doc.RootElement.GetProperty("email").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, doc.RootElement.GetProperty("object_key").GetString());
        Assert.Equal(AuditPayloadSanitizer.Redacted, doc.RootElement.GetProperty("password").GetString());
    }
}
