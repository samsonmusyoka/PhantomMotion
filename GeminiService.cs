using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhantomMotion;

public static class GeminiService
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models";

    public static async Task<string> AskImageAsync(string apiKey, string model, string prompt,
        byte[] pngBytes, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Save a Gemini API key first.");
        if (!Regex.IsMatch(model, "^[A-Za-z0-9._-]+$"))
            throw new InvalidOperationException("The Gemini model name contains invalid characters.");
        if (pngBytes is null || pngBytes.Length == 0)
            throw new InvalidOperationException("Capture a screenshot first.");

        string json = BuildRequestJson(prompt, pngBytes);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Endpoint}/{model}:generateContent");
        request.Headers.Add("x-goog-api-key", apiKey.Trim());
        request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, token);
        string body = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Gemini request failed ({(int)response.StatusCode}): {Truncate(body, 500)}");
        return ParseResponse(body);
    }

    public static string BuildRequestJson(string prompt, byte[] pngBytes)
    {
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = prompt },
                        new { inline_data = new { mime_type = "image/png", data = Convert.ToBase64String(pngBytes) } }
                    }
                }
            }
        };
        return JsonSerializer.Serialize(payload);
    }

    public static string ParseResponse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
        {
            var parts = candidates[0].GetProperty("content").GetProperty("parts");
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
            return valid && parsed
                ? "PASS: Gemini image request and response parsing are valid."
                : "FAIL: Gemini request or response format is incorrect.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..length] + "…";
}
