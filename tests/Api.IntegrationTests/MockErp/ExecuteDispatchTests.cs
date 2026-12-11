using System.Net;
using DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

namespace DealerQuoteToOrder.Api.IntegrationTests.MockErp;

public sealed class ExecuteDispatchTests(MockErpFactory factory) : IClassFixture<MockErpFactory>
{
    [Fact]
    public async Task Execute_without_a_token_is_401_problem_json()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SendExecuteAsync("OIS100MI", "GetHead");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Execute_with_an_unknown_token_is_401()
    {
        using HttpClient client = factory.CreateClient();
        client.UseBearer("not-a-token");

        using HttpResponseMessage response = await client.SendExecuteAsync("OIS100MI", "GetHead");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Execute_with_a_non_bearer_scheme_is_401()
    {
        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", "abc");

        using HttpResponseMessage response = await client.SendExecuteAsync("OIS100MI", "GetHead");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_unknown_program_is_404_problem_json()
    {
        using HttpClient client = await factory.CreateAuthorizedClientAsync();

        using HttpResponseMessage response = await client.SendExecuteAsync("NoSuchMI", "GetHead");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await response.ReadProblemAsync();
    }

    [Fact]
    public async Task Program_names_are_case_sensitive()
    {
        using HttpClient client = await factory.CreateAuthorizedClientAsync();

        using HttpResponseMessage response = await client.SendExecuteAsync("ois100mi", "GetHead");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
