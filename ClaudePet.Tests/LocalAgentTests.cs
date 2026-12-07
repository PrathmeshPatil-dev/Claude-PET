using ClaudePet;

namespace ClaudePet.Tests;

public class LocalAgentTests
{
    [Fact]
    public void Task_is_one_argument_after_the_separator()
    {
        var info = LocalAgent.StartInfo(@"D:\agent", "--selftest \"quoted\" & | stuff");
        Assert.Equal(new[] { "run", "--quiet", "agent.py", "--", "--selftest \"quoted\" & | stuff" }, info.ArgumentList);
        Assert.Equal(@"D:\agent", info.WorkingDirectory);
        Assert.True(info.CreateNoWindow);
        Assert.Equal("1", info.Environment["PYTHONUNBUFFERED"]);
    }

    [Fact]
    public void Steps_answers_and_other_lines()
    {
        Assert.Equal(new LocalAgent.Line("shell", null, """[2] shell {"command": "dir"}"""),
            LocalAgent.Parse("""  [2] shell {"command": "dir"}"""));
        Assert.Equal(new LocalAgent.Line(null, "The folders are: a, b", "agent> The folders are: a, b"),
            LocalAgent.Parse("agent> The folders are: a, b"));
        var error = "Can't reach Ollama at http://127.0.0.1:11434/api/chat. Start the Ollama app and try again.";
        Assert.Equal(new LocalAgent.Line(null, null, error), LocalAgent.Parse(error));
    }
}
