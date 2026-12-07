using ClaudePet;

namespace ClaudePet.Tests;

public class PetChatTests
{
    [Fact]
    public void Request_is_persona_then_history_then_the_new_message()
    {
        var request = PetChat.Request("m", [("user", "hey"), ("assistant", "what the hell do you want")], "a joke");
        var messages = request["messages"]!.AsArray();
        Assert.Equal(["system", "user", "assistant", "user"], messages.Select(m => (string)m!["role"]!));
        Assert.Equal(PetChat.Persona, (string)messages[0]!["content"]!);
        Assert.Equal("a joke", (string)messages[^1]!["content"]!);
        Assert.False((bool)request["stream"]!);
        Assert.Equal(8192, (int)request["options"]!["num_ctx"]!);   // same as the agent, so Ollama keeps one model loaded
        Assert.DoesNotContain("tools", request.Select(p => p.Key));   // talk only: chat can never run anything
    }

    [Fact]
    public void Reply_text_is_read_from_the_response()
    {
        Assert.Equal("Hey yourself, bastard.", PetChat.Content("""{"message":{"role":"assistant","content":" Hey yourself, bastard. "},"done":true}"""));
        Assert.Null(PetChat.Content("""{"message":{"role":"assistant","content":""}}"""));
        Assert.Null(PetChat.Content("""{"error":"model not found"}"""));
        Assert.Null(PetChat.Content("not json"));
    }

    [Fact]
    public void Working_words_are_all_statuses()
    {
        Assert.NotEmpty(PetChat.WorkingWords);
        Assert.All(PetChat.WorkingWords, w => Assert.EndsWith("…", w));
        Assert.Contains(PetChat.Working(new Random(1)), PetChat.WorkingWords);
    }
}
