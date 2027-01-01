using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhantomMotion;

public static class GeminiService
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models";
    public const string DefaultModel = "gemini-3.5-flash-lite";

    public static async Task<string> AskImageAsync(string apiKey, string model, string prompt,
        byte[] pngBytes, CancellationToken token)
    {
        return await AskAsync(apiKey, model, prompt, [pngBytes], token);
    }

    public static async Task<string> AskAsync(string apiKey, string model, string prompt,
        IReadOnlyList<byte[]> pngImages, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Save a Gemini API key first.");
        model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
        if (!Regex.IsMatch(model, "^[A-Za-z0-9._-]+$"))
            throw new InvalidOperationException("The Gemini model name contains invalid characters.");
        if (pngImages is null || pngImages.Any(image => image is null || image.Length == 0))
            throw new InvalidOperationException("One or more images are invalid.");
        if (pngImages.Count > 8)
            throw new InvalidOperationException("A maximum of 8 images can be sent per request.");

        string json = BuildRequestJson(prompt, pngImages);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Endpoint}/{model}:generateContent");
        request.Headers.Add("x-goog-api-key", apiKey.Trim());
        request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, token);
        string body = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(CreateErrorMessage(response.StatusCode, body, model));
        return ParseResponse(body);
    }

    public static string BuildRequestJson(string prompt, byte[] pngBytes)
    {
        return BuildRequestJson(prompt, [pngBytes]);
    }

    public static string BuildRequestJson(string prompt, IReadOnlyList<byte[]> pngImages)
    {
        var parts = new List<object> { new { text = prompt } };
        foreach (byte[] image in pngImages)
            parts.Add(new { inline_data = new { mime_type = "image/png", data = Convert.ToBase64String(image) } });
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = parts.ToArray()
                }
            }
        };
        return JsonSerializer.Serialize(payload);
    }

    public static string ParseResponse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0 &&
            candidates[0].TryGetProperty("content", out var content) &&
            content.TryGetProperty("parts", out var parts))
        {
            var text = new System.Text.StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var value))
                    text.Append(value.GetString());
            }
            if (text.Length > 0)
                return text.ToString();
        }
        if (root.TryGetProperty("promptFeedback", out var feedback) &&
            feedback.TryGetProperty("blockReason", out var reason))
            throw new InvalidOperationException($"Gemini blocked the request: {reason.GetString()}");
        throw new InvalidOperationException("Gemini returned no answer text.");
    }

    public static string SmokeTest()
    {
        try
        {
            byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G'];
            string request = BuildRequestJson("Read the screenshot and answer concisely.", png);
            using var document = JsonDocument.Parse(request);
            var part = document.RootElement.GetProperty("contents")[0].GetProperty("parts")[1];
            bool valid = part.GetProperty("inline_data").GetProperty("mime_type").GetString() == "image/png" &&
                         part.GetProperty("inline_data").GetProperty("data").GetString() == "iVBORw==";
            string response = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Test answer\"}]}}]}";
            bool parsed = ParseResponse(response) == "Test answer";
            bool modelValid = DefaultModel == "gemini-3.5-flash-lite";
            bool errorMapped = CreateErrorMessage(HttpStatusCode.NotFound, "{}", "bad-model").Contains("bad-model");
            string multi = BuildRequestJson("Compare", [png, png]);
            using var multiDocument = JsonDocument.Parse(multi);
            bool multiValid = multiDocument.RootElement.GetProperty("contents")[0].GetProperty("parts").GetArrayLength() == 3;
            string textOnly = BuildRequestJson("Hello", Array.Empty<byte[]>());
            using var textDocument = JsonDocument.Parse(textOnly);
            bool textValid = textDocument.RootElement.GetProperty("contents")[0].GetProperty("parts").GetArrayLength() == 1;
            return valid && parsed && modelValid && errorMapped && multiValid && textValid
                ? "PASS: Gemini text/multi-image request, response parsing, default model, and error mapping are valid."
                : "FAIL: Gemini request or response format is incorrect.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
    }

    private static string CreateErrorMessage(HttpStatusCode status, string body, string model)
    {
        string detail = TryReadGoogleError(body);
        string message = status switch
        {
            HttpStatusCode.BadRequest => "Gemini rejected the request. Check the model name, prompt, and image format.",
            HttpStatusCode.Unauthorized => "Gemini rejected the API key. Save a valid key and try again.",
            HttpStatusCode.Forbidden => "Gemini denied access. Check the API key permissions, quota, and model access.",
            HttpStatusCode.NotFound => $"Gemini model '{model}' was not found. Try {DefaultModel}.",
            HttpStatusCode.TooManyRequests => "Gemini rate limit exceeded. Wait a moment and try again.",
            _ when (int)status >= 500 => "Gemini is temporarily unavailable. Try again later.",
            _ => $"Gemini request failed ({(int)status})."
        };
        return string.IsNullOrWhiteSpace(detail) ? message : $"{message} {Truncate(detail, 300)}";
    }

    private static string TryReadGoogleError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error) &&
                error.TryGetProperty("message", out var message))
                return message.GetString() ?? "";
        }
        catch (JsonException)
        {
        }
        return "";
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..length] + "…";
}
