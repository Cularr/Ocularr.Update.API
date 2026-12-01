using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Ocularr.Update.API.Test
{
    [TestFixture]
    [NonParallelizable]
    public class NightlyFixture
    {
        private const string Linux = "Ocularr.main.{0}.linux-x64.tar.gz";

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
        public async Task a_nightly_release_is_offered_on_nightly_only()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));
            _ingestion.Github.AddRelease("5.0.0.3", true, string.Format(Linux, "5.0.0.3"));
            _ingestion.Github.AddNightly("5.0.0.4", string.Format(Linux, "5.0.0.4"));

            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.Latest("master"), Is.EqualTo("5.0.0.2"));
                Assert.That(await _ingestion.Latest("develop"), Is.EqualTo("5.0.0.3"));
                Assert.That(await _ingestion.Latest("nightly"), Is.EqualTo("5.0.0.4"));
            });
        }

        [Test]
        public async Task stable_and_develop_releases_are_offered_on_nightly()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));
            await _ingestion.Fetch();
            var stable = await _ingestion.Latest("nightly");

            _ingestion.Github.AddRelease("5.0.0.3", true, string.Format(Linux, "5.0.0.3"));
            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(stable, Is.EqualTo("5.0.0.2"));
                Assert.That(await _ingestion.Latest("nightly"), Is.EqualTo("5.0.0.3"));
            });
        }

        [Test]
        public async Task a_replaced_nightly_is_removed()
        {
            _ingestion.Github.AddNightly("5.0.0.4", string.Format(Linux, "5.0.0.4"));
            await _ingestion.Fetch();
            _ingestion.Github.Releases.Clear();
            _ingestion.Github.AddNightly("5.0.0.5", string.Format(Linux, "5.0.0.5"));

            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.File("nightly", "5.0.0.4"), Is.Null);
                Assert.That(await _ingestion.File("nightly", "5.0.0.5"), Is.EqualTo(FakeGithub.AssetUrl(string.Format(Linux, "5.0.0.5"))));
                Assert.That(_ingestion.Count("updatefile"), Is.EqualTo(1));
                Assert.That(_ingestion.Count("update"), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task a_nightly_deleted_during_download_leaves_no_old_nightly()
        {
            _ingestion.Github.AddNightly("5.0.0.4", string.Format(Linux, "5.0.0.4"));
            await _ingestion.Fetch();
            _ingestion.Github.Releases.Clear();
            _ingestion.Github.AddNightly("5.0.0.5", string.Format(Linux, "5.0.0.5"));
            _ingestion.Github.Deleted.Add(string.Format(Linux, "5.0.0.5"));

            Assert.ThrowsAsync<HttpRequestException>(() => _ingestion.Fetch());

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.File("nightly", "5.0.0.4"), Is.Null);
                Assert.That(_ingestion.Count("update WHERE version = '5.0.0.4'"), Is.Zero);
            });
        }

        [Test]
        public async Task a_deleted_prerelease_is_removed_from_develop_and_nightly()
        {
            _ingestion.Github.AddRelease("5.0.0.3", true, string.Format(Linux, "5.0.0.3"));
            await _ingestion.Fetch();
            _ingestion.Github.Releases.Clear();
            _ingestion.Github.AddRelease("5.0.0.5", true, string.Format(Linux, "5.0.0.5"));

            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.File("develop", "5.0.0.3"), Is.Null);
                Assert.That(await _ingestion.File("nightly", "5.0.0.3"), Is.Null);
                Assert.That(await _ingestion.File("develop", "5.0.0.5"), Is.Not.Null);
                Assert.That(_ingestion.Count("updatefile"), Is.EqualTo(2));
                Assert.That(_ingestion.Count("update"), Is.EqualTo(2));
            });
        }

        [Test]
        public async Task a_stable_release_stays_on_master_after_deletion()
        {
            _ingestion.Github.AddRelease("5.0.0.2", false, string.Format(Linux, "5.0.0.2"));
            await _ingestion.Fetch();
            _ingestion.Github.Releases.Clear();
            _ingestion.Github.AddRelease("5.0.0.3", true, string.Format(Linux, "5.0.0.3"));

            await _ingestion.Fetch();

            Assert.That(await _ingestion.File("master", "5.0.0.2"), Is.Not.Null);
        }

        [Test]
        public async Task an_empty_release_list_removes_nothing()
        {
            _ingestion.Github.AddRelease("5.0.0.3", true, string.Format(Linux, "5.0.0.3"));
            await _ingestion.Fetch();
            _ingestion.Github.Releases.Clear();

            await _ingestion.Fetch();

            Assert.Multiple(async () =>
            {
                Assert.That(await _ingestion.Latest("develop"), Is.EqualTo("5.0.0.3"));
                Assert.That(await _ingestion.Latest("nightly"), Is.EqualTo("5.0.0.3"));
                Assert.That(_ingestion.Count("updatefile"), Is.EqualTo(2));
                Assert.That(_ingestion.Count("update"), Is.EqualTo(2));
            });
        }
    }
}
