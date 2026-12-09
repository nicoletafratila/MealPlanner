using System.Globalization;
using MealPlanner.UI.Mobile.Services;

namespace MealPlanner.UI.Mobile.Tests.Services
{
    [TestFixture]
    public class CulturePreferenceServiceTests
    {
        private const string PreferenceKey = "AppCulture";

        private CultureInfo _originalCulture = null!;
        private CultureInfo _originalUICulture = null!;
        private CulturePreferenceService _service = null!;

        [SetUp]
        public void SetUp()
        {
            _originalCulture = CultureInfo.CurrentCulture;
            _originalUICulture = CultureInfo.CurrentUICulture;
            Preferences.Default.Remove(PreferenceKey);
            _service = new CulturePreferenceService();
        }

        [TearDown]
        public void TearDown()
        {
            Preferences.Default.Remove(PreferenceKey);
            CultureInfo.CurrentCulture = _originalCulture;
            CultureInfo.CurrentUICulture = _originalUICulture;
            CultureInfo.DefaultThreadCurrentCulture = null;
            CultureInfo.DefaultThreadCurrentUICulture = null;
        }

        [Test]
        public void GetCulture_NothingStored_ReturnsEnUsDefault()
        {
            var result = _service.GetCulture();

            Assert.That(result, Is.EqualTo("en-US"));
        }

        [Test]
        public void SetCulture_PersistsSoGetCultureReturnsIt()
        {
            _service.SetCulture("ro-RO");

            Assert.That(_service.GetCulture(), Is.EqualTo("ro-RO"));
        }

        [Test]
        public void SetCulture_RoRo_SetsUICultureToRoRo()
        {
            _service.SetCulture("ro-RO");

            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("ro-RO"));
        }

        [Test]
        public void SetCulture_RoRo_KeepsFormattingCultureAsEnUs()
        {
            // Regression test: CurrentCulture (number/date formatting) must never follow the UI
            // language, otherwise formatted values (e.g. dates in filters) stop round-tripping
            // through the RecipeBook/MealPlanner APIs, which don't share this culture context.
            _service.SetCulture("ro-RO");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo("en-US"));
                Assert.That(CultureInfo.DefaultThreadCurrentCulture?.Name, Is.EqualTo("en-US"));
            }
        }

        [Test]
        public void SetCulture_EnUs_SetsUICultureToEnUsAndKeepsFormattingCultureEnUs()
        {
            _service.SetCulture("en-US");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("en-US"));
                Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo("en-US"));
            }
        }

        [Test]
        public void SetCulture_SetsDefaultThreadCurrentUICulture_ForFutureThreads()
        {
            _service.SetCulture("ro-RO");

            Assert.That(CultureInfo.DefaultThreadCurrentUICulture?.Name, Is.EqualTo("ro-RO"));
        }

        [Test]
        public void ApplyStoredCulture_NothingStored_AppliesEnUsUICulture()
        {
            CultureInfo.CurrentUICulture = new CultureInfo("ro-RO");

            _service.ApplyStoredCulture();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("en-US"));
                Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo("en-US"));
            }
        }

        [Test]
        public void ApplyStoredCulture_PreviouslyPersistedCulture_ReappliesIt()
        {
            _service.SetCulture("ro-RO");
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            CultureInfo.CurrentCulture = new CultureInfo("en-US");

            _service.ApplyStoredCulture();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("ro-RO"));
                Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo("en-US"));
            }
        }
    }
}
