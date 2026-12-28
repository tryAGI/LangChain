using LangChain.Chains.StackableChains.Agents.Tools;
using LangChain.Schema;
using Microsoft.Extensions.AI;
using Moq;
using static LangChain.Chains.Chain;

namespace LangChain.Core.UnitTests.Chains.Agents;

[TestFixture]
public class ReActAgentExecutorChainTests
{
    private const string FinalAnswer = "I now know the final answer\nFinal Answer: done";

    [TestCase("GoogleSearch", "GoogleSearch")]
    [TestCase("GoogleSearch", "googlesearch")]
    [TestCase("search", "search")]
    [TestCase("search", "Search")]
    public async Task ToolNameIsMatchedIgnoringCase(string toolName, string requestedName)
    {
        var tool = new RecordingTool(toolName);
        var prompts = new List<string>();
        var chatClient = CreateChatClient(prompts, CallTool(requestedName), FinalAnswer);

        var result = await RunAgentAsync(chatClient, tool);

        result.Should().Be("done");
        tool.Inputs.Should().Equal("some input");
        prompts.Should().HaveCount(2);
        prompts[1].Should().Contain("Observation: tool result");
    }

    [Test]
    public async Task UnknownToolIsReportedToTheModel()
    {
        var tool = new RecordingTool("search");
        var prompts = new List<string>();
        var chatClient = CreateChatClient(prompts, CallTool("calculator"), FinalAnswer);

        var result = await RunAgentAsync(chatClient, tool);

        result.Should().Be("done");
        tool.Inputs.Should().BeEmpty();
        prompts.Should().HaveCount(2);
        prompts[1].Should().Contain("Observation: You don't have this tool");
    }

    private static string CallTool(string name) =>
        $"I should use a tool\nAction: {name}\nAction Input: some input\n";

    private static async Task<string?> RunAgentAsync(IChatClient chatClient, AgentTool tool)
    {
        var chain = Set("question", "input")
            | ReActAgentExecutor(chatClient, inputKey: "input", outputKey: "result").UseTool(tool);

        return await chain.RunAsync("result");
    }

    private static IChatClient CreateChatClient(List<string> prompts, params string[] responses)
    {
        var queue = new Queue<string>(responses);
        var mock = new Mock<IChatClient>();
        mock
            .Setup(x => x.GetResponseAsync(
                It.IsAny<IEnumerable<ChatMessage>>(),
                It.IsAny<ChatOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<ChatMessage> messages, ChatOptions? _, CancellationToken _) =>
            {
                prompts.Add(string.Join("\n", messages.Select(x => x.Text)));
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, queue.Dequeue()));
            });

        return mock.Object;
    }

    private sealed class RecordingTool(string name) : AgentTool(name, "test tool")
    {
        public List<string> Inputs { get; } = [];

        public override Task<string> ToolTask(string input, CancellationToken token = default)
        {
            Inputs.Add(input);
            return Task.FromResult("tool result");
        }
    }
}
