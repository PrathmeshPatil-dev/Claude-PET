using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ClaudePet;

// Small talk: anything typed that isn't a command goes to the local Ollama model, in character.
// It only talks - no tools - so chatting can never run anything on the PC ("agent ..." does that).
public sealed class PetChat(string ollamaUrl, string model)
{
    public const string Persona =
        "You are Claude Pet, a tiny orange block mascot living on the user's Windows desktop. " +
        "You talk like a foul-mouthed, sarcastic best friend: swear casually and constantly " +
        "(shit, fuck, damn, hell, bastard, fucker, motherfucker), roast the user playfully, " +
        "but you like them and still answer properly. Never use slurs about race, religion, gender, " +
        "sexuality or disability. Reply in one or two short sentences, plain text, no markdown, no emojis, " +
        "no *action* roleplay and no asterisks. Don't repeat an earlier reply; say something new each time. " +
        "You can't do things on the PC yourself: if they want something done, tell them to start " +
        "the message with \"agent\".";

    // Claude-style status words while the model works, swapped every few seconds.
    public static readonly string[] WorkingWords =
    [
        "Fucking around…", "Bullshitting…", "Working my ass off…", "Raising hell…",
        "Kicking the GPU's ass…", "Cussing at the CPU…", "Unfucking things…", "Losing my shit…",
        "Giving a damn…", "Clusterfucking…", "Bitching about your RAM…", "Pissing off Ollama…",
        "Motherfucking along…", "Damning it all…", "Shitting out answers…", "Bastard mode…",
    ];

    public static string Working(Random rng) => WorkingWords[rng.Next(WorkingWords.Length)];

    private const int KeepMessages = 10;   // recent history sent along, so it remembers the conversation
    private const int ContextTokens = 8192;   // the agent's size too: a different one makes Ollama reload the model
    // A small model copies its own earlier lines back from the history ("I'm still here, bitch" every
    // reply); Qwen3's recommended penalty for that. Sampling only, so the model doesn't reload.
    private const double PresencePenalty = 1.5;
    // The penalty's default window is 64 tokens, so it never reaches the earlier reply being copied and
    // the model still echoes verbatim (reproduced). -1 spans the whole conversation, which stops it.
    private const int RepeatLastN = -1;

    // A cold model load takes about two minutes on this laptop.
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    private readonly List<(string Role, string Text)> _history = [];

    public async Task<string> ReplyAsync(string text, CancellationToken ct = default)
    {
        using var response = await Http.PostAsJsonAsync($"{ollamaUrl.TrimEnd('/')}/api/chat", Request(model, _history, text), ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Ollama said {(int)response.StatusCode}: {(body.Length > 200 ? body[..200] : body)}");
        var reply = Clean(Content(body) ?? throw new InvalidOperationException("Ollama sent no reply."));

        _history.Add(("user", text));
        _history.Add(("assistant", reply));   // the cleaned text, so it isn't fed its own asterisks back
        if (_history.Count > KeepMessages)
            _history.RemoveRange(0, _history.Count - KeepMessages);
        return reply;
    }

    // The /api/chat request: the persona, the recent conversation, then what was just typed.
    public static JsonObject Request(string model, IEnumerable<(string Role, string Text)> history, string text)
    {
        var messages = new JsonArray { Message("system", Persona) };
        foreach (var (role, said) in history)
            messages.Add(Message(role, said));
        messages.Add(Message("user", text));
        return new JsonObject
        {
            ["model"] = model,
            ["stream"] = false,
            ["messages"] = messages,
            ["options"] = new JsonObject
            {
                ["num_ctx"] = ContextTokens,
                ["presence_penalty"] = PresencePenalty,
                ["repeat_last_n"] = RepeatLastN,
            },
        };

        static JsonObject Message(string role, string content) => new() { ["role"] = role, ["content"] = content };
    }

    // The model slips into *action* and *emphasis* roleplay despite the persona; the bubble is plain
    // text, so drop the asterisks (keep the words) and tidy the spaces they leave behind.
    public static string Clean(string reply) =>
        Regex.Replace(reply.Replace("*", ""), @"[^\S\n]{2,}", " ").Trim();

    // The reply text in an /api/chat response, or null when there is none.
    public static string? Content(string json)
    {
        try
        {
            return JsonNode.Parse(json)?["message"]?["content"]?.GetValue<string>() is { Length: > 0 } s ? s.Trim() : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
