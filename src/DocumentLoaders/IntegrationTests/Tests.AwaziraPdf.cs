namespace LangChain.DocumentLoaders.IntegrationTests;

public partial class Tests
{
    [Test]
    public async Task AwaziraPdf()
    {
        var loader = new AwaziraPdfLoader();
        var documents = await loader.LoadAsync(DataSource.FromStream(H.Resources.sample_pdf.AsStream()));

        documents.Should().HaveCountGreaterThan(1);

        // check text from page 1
        documents.First().PageContent.Should().Contain("A Simple PDF File");

        // check text from page 2
        documents.Skip(1).First().PageContent.Should().Contain("Simple PDF File 2");
    }
}
