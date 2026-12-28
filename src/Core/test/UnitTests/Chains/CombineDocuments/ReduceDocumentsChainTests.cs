using LangChain.Chains.CombineDocuments;
using LangChain.Chains.LLM;
using LangChain.DocumentLoaders;
using LangChain.Prompts;
using LangChain.Providers;
using LangChain.Schema;
using Microsoft.Extensions.AI;
using Moq;

namespace LangChain.Core.UnitTests.Chains.CombineDocuments;

[TestFixture]
public class ReduceDocumentsChainTests
{
    [Test]
    public async Task CollapseAndSummarize()
    {
        var document1 = new Document("First page text. Lorem ipsum dolor sit amet, consetetur sadipscing elitr.");
        var document2 = new Document("Second page different text. Lorem ipsum dolor sit amet, consetetur sadipscing elitr.");

        var combineLlmChain = CreateFakeLlmChain(
            _ => "summarized",
            PromptTemplate.FromTemplate("Summarize this content: {content}"));

        var combineDocumentsChain = new StuffDocumentsChain(new StuffDocumentsChainInput(combineLlmChain.Object));

        var collapsed = new Dictionary<string, string>
        {
            [document1.PageContent] = "first collapsed",
            [document2.PageContent] = "second collapsed",
        };

        var collapseLlmChain = CreateFakeLlmChain(
            values => collapsed[values.Value["content"].ToString() ?? ""],
            PromptTemplate.FromTemplate("Collapse this content: {content}"));

        var collapseDocumentsChain = new StuffDocumentsChain(new StuffDocumentsChainInput(collapseLlmChain.Object));

        var input = new ReduceDocumentsChainInput
        {
            CombineDocumentsChain = combineDocumentsChain,
            CollapseDocumentsChain = collapseDocumentsChain,
            TokenMax = 100,
        };

        var chain = new ReduceDocumentsChain(input);

        chain.InputKeys.Should().HaveCount(1);
        chain.InputKeys[0].Should().BeEquivalentTo("input_documents");

        chain.OutputKeys.Should().HaveCount(1);
        chain.OutputKeys[0].Should().BeEquivalentTo("output_text");

        chain.ChainType().Should().BeEquivalentTo("reduce_documents_chain");

        var result = await chain.CombineDocsAsync(new[]
        {
            document1,
            document2,
        }, new Dictionary<string, object>());

        result.Output.Should().BeEquivalentTo("summarized");
        result.OtherKeys.Should().BeEmpty();

        AssertLlmChainPredictCalledWithContent(collapseLlmChain, "content", document1.PageContent);
        AssertLlmChainPredictCalledWithContent(collapseLlmChain, "content", document2.PageContent);

        AssertLlmChainPredictCalledWithContent(combineLlmChain, "content", "first collapsed\n\nsecond collapsed");
    }

    [TestCase(new[] { "aaaa", "bbbb", "cccc", "dddd" }, new[] { "aaaa\n\nbbbb", "cccc\n\ndddd" })]
    [TestCase(new[] { "aaaa", "bbbb", "cccccccc" }, new[] { "aaaa\n\nbbbb", "cccccccc" })]
    [TestCase(new[] { "aaaa", "bbbb", "cccc" }, new[] { "aaaa\n\nbbbb", "cccc" })]
    public async Task EachDocumentIsCollapsedOnce(string[] contents, string[] expectedBatches)
    {
        var batches = new List<string>();
        var combineLlmChain = CreateFakeLlmChain(
            _ => "summarized",
            PromptTemplate.FromTemplate("{content}"));
        var collapseLlmChain = CreateFakeLlmChain(
            values =>
            {
                batches.Add(values.Value["content"].ToString() ?? "");
                return "x";
            },
            PromptTemplate.FromTemplate("{content}"));

        // Token count is the text length, so two short documents and a separator fit exactly.
        var chain = new ReduceDocumentsChain(new ReduceDocumentsChainInput
        {
            CombineDocumentsChain = new StuffDocumentsChain(new StuffDocumentsChainInput(combineLlmChain.Object)),
            CollapseDocumentsChain = new StuffDocumentsChain(new StuffDocumentsChainInput(collapseLlmChain.Object)),
            TokenMax = 10,
        });

        var result = await chain.CombineDocsAsync(
            contents.Select(x => new Document(x)).ToArray(),
            new Dictionary<string, object>());

        result.Output.Should().Be("summarized");
        batches.Should().Equal(expectedBatches);
    }

    private void AssertLlmChainPredictCalledWithContent(Mock<ILlmChain> mock, string valueKey, string content)
    {
        mock
            .Verify(
                m => m.PredictAsync(
                    It.Is<ChainValues>(x => x.Value[valueKey].ToString() == content),
                    It.IsAny<CancellationToken>()),
                Times.Once());
    }

    private Mock<ILlmChain> CreateFakeLlmChain(
        Func<ChainValues, string> predict,
        PromptTemplate promptTemplate)
    {
        var mock = new Mock<ILlmChain>();

        mock.Setup(x => x
                .PredictAsync(It.IsAny<ChainValues>(), It.IsAny<CancellationToken>()))
            .Returns<ChainValues, CancellationToken>((value, _) => Task.FromResult((object)predict(value)));

        mock.Setup(x => x.Prompt)
            .Returns(promptTemplate);

        mock.Setup(x => x.InputKeys)
            .Returns(Array.Empty<string>());

        var chatClientMock = new Mock<IChatClient>();
        var supportsCountTokensMock = chatClientMock.As<ISupportsCountTokens>();
        supportsCountTokensMock
            .Setup(x => x.CountTokens(It.IsAny<string>()))
            .Returns<string>(text => text.Length);

        mock
            .Setup(x => x.Llm)
            .Returns(chatClientMock.Object);

        return mock;
    }
}