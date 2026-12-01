using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Octokit;
using Octokit.Internal;
using Ocularr.Update.API.Release.Github;

namespace Ocularr.Update.API.Test
{
    public sealed class ReleaseIngestion : IDisposable
    {
        private readonly TestDatabase _database;

        public ReleaseIngestion()
        {
            _database = new TestDatabase();
            Github = new FakeGithub();
            Factory = new ServiceFactory(
                new Dictionary<string, string>
                {
                    ["ConnectionStrings:Database"] = _database.ConnectionString,
                    ["Update:GithubOrg"] = "Cularr",
                    ["Update:BranchRedirects:main"] = "master"
                },
                x =>
                {
                    x.AddSingleton(new GitHubClient(new Connection(new ProductHeaderValue("test"), new Uri(FakeGithub.ApiUrl), new InMemoryCredentialStore(Credentials.Anonymous), new HttpClientAdapter(() => Github), new SimpleJsonSerializer())));
                    x.AddHttpClient(nameof(GithubReleaseSource)).ConfigurePrimaryHttpMessageHandler(() => Github);
                });
        }

        public FakeGithub Github { get; }

        public ServiceFactory Factory { get; }

        public async Task<List<string>> Fetch()
        {
            using var scope = Factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<GithubReleaseSource>().FetchReleasesAsync();
        }

        public async Task<string> Latest(string branch, HttpClient client = null)
        {
            var package = await Package(branch, "linux", client);
            return package.ValueKind == JsonValueKind.Undefined ? null : package.GetProperty("version").GetString();
        }

        public async Task<JsonElement> Package(string branch, string os, HttpClient client = null, string arch = "X64")
        {
            client ??= Factory.CreateClient();
            var response = await client.GetFromJsonAsync<JsonElement>($"/v1/update/{branch}?version=5.0.0.1&os={os}&runtime=netcore&arch={arch}");
            return response.TryGetProperty("updatePackage", out var package) ? package : default;
        }

        public async Task<string> File(string branch, string version)
        {
            var response = await Factory.Client().GetAsync($"/v1/update/{branch}/updatefile?version={version}&os=linux&arch=X64");
            return response.Headers.Location?.ToString();
        }

        public long Count(string table)
        {
            using var connection = new NpgsqlConnection(_database.ConnectionString);
            connection.Open();
            using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection);
            return (long)command.ExecuteScalar();
        }

        public void Dispose()
        {
            Factory.Dispose();
            _database.Dispose();
        }
    }
}
