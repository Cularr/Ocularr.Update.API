using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;
using Ocularr.Update.API.Release.Github;
using Ocularr.Update.API.TaskQueue;

namespace Ocularr.Update.API.Test
{
    [TestFixture]
    [NonParallelizable]
    public class IngestionFixture
    {
        private const string Linux = "Ocularr.main.{0}.linux-x64.tar.gz";
        private const string Windows = "Ocularr.main.{0}.win-x64.zip";

        private ReleaseIngestion _ingestion;

        [SetUp]
        public void SetUp()
        {
            _ingestion = new ReleaseIngestion();
        }

        [TearDown]
        public void TearDown()
        {
            _ingestion?.Dispose();
        }

        [Test]
        public async Task a_stable_release_is_offered_on_master_and_develop()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));

            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.Latest("master"), Is.EqualTo("5.0.0.2"));
                Assert.That(await _ingestion.Latest("develop"), Is.EqualTo("5.0.0.2"));
            });
        }

        [Test]
        public async Task a_prerelease_is_not_offered_on_master()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));
            _ingestion.Github.AddRelease("5.0.0.3", true, string.Format(Linux, "5.0.0.3"));

            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.Latest("master"), Is.EqualTo("5.0.0.2"));
                Assert.That(await _ingestion.Latest("develop"), Is.EqualTo("5.0.0.3"));
            });
        }

        [Test]
        public async Task an_unknown_branch_is_served_from_master()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));

            await _ingestion.Fetch();

            Assert.That(await _ingestion.Latest("invalid_branch"), Is.EqualTo("5.0.0.2"));
        }

        [Test]
        public async Task the_main_branch_is_served_from_master()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));

            await _ingestion.Fetch();

            Assert.That(await _ingestion.Latest("main"), Is.EqualTo("5.0.0.2"));
        }

        [TestCase("osx", "Arm64", "Ocularr.main.5.0.0.2.osx-arm64.tar.gz")]
        [TestCase("osx", "X64", "Ocularr.main.5.0.0.2.osx-x64.tar.gz")]
        [TestCase("bsd", "X64", "Ocularr.main.5.0.0.2.freebsd-x64.tar.gz")]
        [TestCase("bsd", "Arm64", null)]
        [TestCase("windows", "X64", "Ocularr.main.5.0.0.2.win-x64.zip")]
        public async Task every_platform_gets_the_file_for_its_architecture(string os, string arch, string expected)
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, "Ocularr.main.5.0.0.2.osx-x64.tar.gz", "Ocularr.main.5.0.0.2.osx-arm64.tar.gz", "Ocularr.main.5.0.0.2.freebsd-x64.tar.gz", "Ocularr.main.5.0.0.2.win-x64.zip", "Ocularr.main.5.0.0.2.win-x64-installer.exe");

            await _ingestion.Fetch();
            var package = await _ingestion.Package("master", os, arch: arch);

            Assert.That(package.ValueKind == JsonValueKind.Undefined ? null : package.GetProperty("filename").GetString(), Is.EqualTo(expected));
        }

        [Test]
        public async Task a_partial_import_is_completed_on_the_next_refresh()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));
            await _ingestion.Fetch();
            _ingestion.Github.Releases.Clear();
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"), string.Format(Windows, "5.0.0.2"), "Ocularr.main.5.0.0.2.unknown.txt");

            var repaired = await _ingestion.Fetch();
            var again = await _ingestion.Fetch();

            var update = await _ingestion.Package("master", "windows");
            Assert.Multiple(() =>
            {
                Assert.That(repaired, Is.EquivalentTo(new[] { "master", "develop", "nightly" }));
                Assert.That(again, Is.Empty);
                Assert.That(update.GetProperty("version").GetString(), Is.EqualTo("5.0.0.2"));
                Assert.That(update.GetProperty("hash").GetString(), Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(FakeGithub.AssetBytes(string.Format(Windows, "5.0.0.2"))))));
                Assert.That(_ingestion.Github.Downloads.Count(x => x == string.Format(Linux, "5.0.0.2")), Is.EqualTo(3));
                Assert.That(_ingestion.Github.Downloads.Count(x => x == string.Format(Windows, "5.0.0.2")), Is.EqualTo(3));
            });
        }

        [Test]
        public async Task the_refresh_service_queues_a_github_refresh_at_start()
        {
            var queue = new RecordingQueue();
            using var factory = _ingestion.Factory.WithWebHostBuilder(x => x
                .ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string> { ["Update:RefreshInterval"] = "03:00:00" }))
                .ConfigureServices(s => s.AddSingleton<IBackgroundTaskQueue>(queue)));
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));

            factory.CreateClient();
            await (await queue.First)(default);

            Assert.That(await _ingestion.Latest("master", factory.CreateClient()), Is.EqualTo("5.0.0.2"));
        }

        [Test]
        public async Task the_refresh_service_can_be_turned_off()
        {
            var queue = new RecordingQueue();
            using var factory = _ingestion.Factory.WithWebHostBuilder(x => x.ConfigureServices(s => s.AddSingleton<IBackgroundTaskQueue>(queue)));

            factory.CreateClient();
            await Task.Delay(200);

            Assert.Multiple(() =>
            {
                Assert.That(queue.Count, Is.Zero);
                Assert.That(factory.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested, Is.False);
            });
        }

        [TestCase(null, "https://api.github.com/")]
        [TestCase("https://github.test/", "https://github.test/api/v3/")]
        public void the_github_url_is_configurable(string githubUrl, string expected)
        {
            var client = GithubReleaseSource.CreateClient(new Config { GithubUrl = githubUrl, GithubToken = "token" });

            Assert.Multiple(() =>
            {
                Assert.That(client.Connection.BaseAddress, Is.EqualTo(new Uri(expected)));
                Assert.That(client.Credentials.Password, Is.EqualTo("token"));
            });
        }
    }
}
