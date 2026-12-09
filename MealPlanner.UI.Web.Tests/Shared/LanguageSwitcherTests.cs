using System.Globalization;
using Bunit;
using MealPlanner.UI.Web.Shared;

namespace MealPlanner.UI.Web.Tests.Shared
{
    [TestFixture]
    public class LanguageSwitcherTests
    {
        private BunitContext _ctx = null!;
        private CultureInfo _originalUICulture = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();
            _originalUICulture = CultureInfo.CurrentUICulture;
        }

        [TearDown]
        public void TearDown()
        {
            CultureInfo.CurrentUICulture = _originalUICulture;
            _ctx.Dispose();
        }

        [Test]
        public void Render_ShowsALinkForEachSupportedLanguage()
        {
            var cut = _ctx.Render<LanguageSwitcher>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("culture/set?culture=en-US&amp;redirectUri="));
                Assert.That(cut.Markup, Does.Contain("culture/set?culture=ro-RO&amp;redirectUri="));
            }
        }

        [Test]
        public void Render_CurrentUICultureEnUs_MarksEnglishFlagActive_AndNotRomanian()
        {
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");

            var cut = _ctx.Render<LanguageSwitcher>();

            var englishLink = cut.Find("a[href*='culture=en-US']");
            var romanianLink = cut.Find("a[href*='culture=ro-RO']");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(englishLink.QuerySelector("span")!.ClassList, Does.Contain("active"));
                Assert.That(romanianLink.QuerySelector("span")!.ClassList, Does.Not.Contain("active"));
            }
        }

        [Test]
        public void Render_CurrentUICultureRoRo_MarksRomanianFlagActive_AndNotEnglish()
        {
            CultureInfo.CurrentUICulture = new CultureInfo("ro-RO");

            var cut = _ctx.Render<LanguageSwitcher>();

            var englishLink = cut.Find("a[href*='culture=en-US']");
            var romanianLink = cut.Find("a[href*='culture=ro-RO']");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(romanianLink.QuerySelector("span")!.ClassList, Does.Contain("active"));
                Assert.That(englishLink.QuerySelector("span")!.ClassList, Does.Not.Contain("active"));
            }
        }

        [Test]
        public void Render_CurrentUICultureEnUs_UsesEnglishTooltipTextOnBothFlags()
        {
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");

            var cut = _ctx.Render<LanguageSwitcher>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Find("a[href*='culture=en-US']").GetAttribute("title"), Is.EqualTo("Switch to English"));
                Assert.That(cut.Find("a[href*='culture=ro-RO']").GetAttribute("title"), Is.EqualTo("Switch to Română"));
            }
        }

        [Test]
        public void Render_CurrentUICultureRoRo_UsesRomanianTooltipTextOnBothFlags()
        {
            CultureInfo.CurrentUICulture = new CultureInfo("ro-RO");

            var cut = _ctx.Render<LanguageSwitcher>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Find("a[href*='culture=en-US']").GetAttribute("title"), Is.EqualTo("Comută pe English"));
                Assert.That(cut.Find("a[href*='culture=ro-RO']").GetAttribute("title"), Is.EqualTo("Comută pe Română"));
            }
        }

        [Test]
        public void Render_UsesFlagIconsCssClasses_ForEachCountry()
        {
            var cut = _ctx.Render<LanguageSwitcher>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Find("a[href*='culture=en-US']").QuerySelector("span")!.ClassList, Does.Contain("fi-us"));
                Assert.That(cut.Find("a[href*='culture=ro-RO']").QuerySelector("span")!.ClassList, Does.Contain("fi-ro"));
            }
        }

        [Test]
        public void Render_Links_DisableEnhancedNavigation_SoCultureCookieTakesEffectOnAFullReload()
        {
            var cut = _ctx.Render<LanguageSwitcher>();

            var links = cut.FindAll("a.language-switcher");

            Assert.That(links, Has.Count.GreaterThan(0));
            foreach (var link in links)
                Assert.That(link.GetAttribute("data-enhance-nav"), Is.EqualTo("false"));
        }
    }
}
