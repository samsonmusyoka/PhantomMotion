using System.IO;
using System.Text.Json;

namespace PhantomMotion;

public sealed record ChatMessage(string Role, string Text, DateTime Timestamp);

public sealed class ChatSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "New chat";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public List<ChatMessage> Messages { get; set; } = [];
}

public sealed class ChatStore
{
    private readonly string filePath;

    public ChatStore(string? dataDirectory = null)
    {
        string root = dataDirectory ?? AppData.Root;
        Directory.CreateDirectory(root);
        filePath = Path.Combine(root, "chats.json");
    }

    public List<ChatSession> Sessions { get; private set; } = [];
    public string? ActiveId { get; private set; }

    public ChatSession ActiveSession => Sessions.FirstOrDefault(session => session.Id == ActiveId) ?? Sessions.FirstOrDefault()!;

    public void Load()
    {
        if (!File.Exists(filePath))
        {
            Sessions = [];
            ActiveId = null;
            return;
        }
        try
        {
            var data = JsonSerializer.Deserialize<ChatStoreFile>(File.ReadAllText(filePath));
            Sessions = data?.Sessions ?? [];
            ActiveId = data?.ActiveId;
            if (Sessions.Count > 0 && ActiveId is null)
                ActiveId = Sessions[0].Id;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Sessions = [];
            ActiveId = null;
        }
    }

    public ChatSession NewChat()
    {
        var session = new ChatSession();
        Sessions.Insert(0, session);
        ActiveId = session.Id;
        Save();
        return session;
    }

    public void SetActive(string id)
    {
        if (Sessions.Any(session => session.Id == id))
        {
            ActiveId = id;
            Save();
        }
    }

    public void Delete(string id)
    {
        Sessions.RemoveAll(session => session.Id == id);
        if (ActiveId == id)
            ActiveId = Sessions.FirstOrDefault()?.Id;
        Save();
    }

    public void Append(ChatSession session, string role, string text)
    {
        session.Messages.Add(new ChatMessage(role, text, DateTime.Now));
        session.UpdatedAt = DateTime.Now;
        if (session.Title == "New chat" && role == "user" && !string.IsNullOrWhiteSpace(text))
            session.Title = text.Length > 42 ? text[..42] + "…" : text;
        Save();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            File.WriteAllText(filePath, JsonSerializer.Serialize(new ChatStoreFile
            {
                Sessions = Sessions,
                ActiveId = ActiveId
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static string SmokeTest()
    {
        string directory = Path.Combine(Path.GetTempPath(), "PhantomMotion-chat-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ChatStore(directory);
            store.Load();
            var first = store.NewChat();
            store.Append(first, "user", "Hello");
            store.Append(first, "assistant", "Hi there");
            var second = store.NewChat();
            store.SetActive(first.Id);
            var reloaded = new ChatStore(directory);
            reloaded.Load();
            bool valid = reloaded.Sessions.Count == 2 && reloaded.ActiveSession.Id == first.Id &&
                         reloaded.ActiveSession.Messages.Count == 2 && reloaded.ActiveSession.Title == "Hello";
            return valid ? "PASS: chat sessions persist and restore correctly." : "FAIL: chat persistence failed.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    private sealed class ChatStoreFile
    {
        public List<ChatSession> Sessions { get; set; } = [];
        public string? ActiveId { get; set; }
    }
}
