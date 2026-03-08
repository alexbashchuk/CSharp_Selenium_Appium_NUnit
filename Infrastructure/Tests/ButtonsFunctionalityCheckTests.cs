using NUnit.Framework;
using System.Threading;
using System.Xml.Linq;
namespace CSharp_Appium.Infrastructure.Tests;

[TestFixture, NonParallelizable]
// One emulator + one appium session - for stability runs on local machine or CI/CD agent.
// Better to run in sequence to avoid potential flakiness from parallel access to shared emulator/appium resources.
public class ButtonsFunctionalityCheckTests : BaseMobileTest
{
    private POM_LandingPage? _landingPage;

    protected POM_LandingPage LandingPage =>
        _landingPage ??= new POM_LandingPage(driver);

    // Define test data for parameterized test
    private static readonly string[] Experiences =
    {
        "Experience at Southern Company",
        "Experience at Lockheed Martin",
        "Experience at Fiserv",
        "Experience at Ford Motor Company",
        "Experience at Royal Caribbean Ltd.",
        "Experience at Canfield Scientific",
        "Experience at Zodiac Interactive"
    };

    [Test, Order(1)]
    public void CheckLandingPageAccessAbility()
    {
        // driver is already initialized
        var currentUrl = driver.Url;
        Assert.That(currentUrl, Does.Contain("alexbashchuk.github.io")); // Check that we are on the correct page
    }

    [Test, Order(2)]
    public void CheckExperienceBlockVisibility()
    {
        // Scroll to the experience block on the page
        var ProfessionalExperienceBlock = LandingPage.GetProfessionalExperienceBlock;
        Assert.That(LandingPage.IsVisible(ProfessionalExperienceBlock), Is.True, "Expected Experience Block to be visible");
    }

    [Test, Order(3), TestCaseSource(nameof(Experiences))]
    public void CheckWorkDescriptionBlock(string experienceText)
    {
        // Define and check availability of particular Company block on the moibile web page
        var CompanyExperienceBlock = LandingPage.GetCompanyExperienceBlock(experienceText);
        Assert.That(CompanyExperienceBlock, Is.Not.Null, experienceText + " block should be present on the page");

        // Define and check availability of "Choose Work Description" button inside that block
        var ChooseWorkDescriptionButton = LandingPage.GetChooseWorkDescriptionButton;
        Assert.That(ChooseWorkDescriptionButton, Is.Not.Null, "Expected 'Choose Work Description' button to be present in the " + experienceText + " block");

        LandingPage.ClickChooseWorkDescription();

        // Define and check availability of "Short Details" button after clicking "Choose Work Description" button
        var ShortDetailsButton = LandingPage.GetShortDetailsButton;
        Assert.That(ShortDetailsButton, Is.Not.Null, "Expected 'Short Details' button to be present after clicking 'Choose Work Description' button in the " + experienceText + " block");

        LandingPage.ClickShortDetailsButton();

        // Validate functionality of "Short Details" button
        String? HeaderShort = LandingPage.GetWorkStoryHeaderText();
        Assert.That(HeaderShort, Is.EqualTo("Work description"));

        // Define and check availability of "Long Story" button after clicking "Short Details" button
        var LongStoryButton = LandingPage.GetLongStoryButton;
        Assert.That(LongStoryButton, Is.Not.Null, "Expected 'Long Story' button to be present after clicking 'Short Details' button in the " + experienceText + " block");

        LandingPage.ClickLongStoryButton();

        // Validate functionality of "Long Story" button
        String? HeaderLong = LandingPage.GetWorkStoryHeaderText();
        Assert.That(HeaderLong, Is.EqualTo("Work story"));

        // Define and check availability of "Hide description" button after clicking "Long Story" button
        var HideDescriptionButton = LandingPage.GetHideDescriptionButton;
        Assert.That(HideDescriptionButton, Is.Not.Null, "Expected 'Hide description' button to be present in the " + experienceText + " block");

        LandingPage.ClickHideDescriptionButton();

        // Validate functionality of "Hide description" button
        Assert.That(LandingPage.GetShortDetailsButton, Is.Null, "Expected 'Short Details' button to be hidden after clicking 'Hide description' button in the " + experienceText + " block");
        Assert.That(LandingPage.GetLongStoryButton, Is.Null, "Expected 'Long Story' button to be hidden after clicking 'Hide description' button in the " + experienceText + " block");
        Assert.That(LandingPage.GetHideDescriptionButton, Is.Null, "Expected 'Hide Description' button to be hidden after clicking 'Hide description' button in the " + experienceText + " block");
        Assert.That(LandingPage.IsWorkStoryHeaderVisible(), Is.False, "Expected Work Story Header button to be unavailable after clicking 'Hide description' button in the " + experienceText + " block");
    }
}