using OpenQA.Selenium;
using OpenQA.Selenium.Appium.Android;
using OpenQA.Selenium.Support.UI;

namespace CSharp_Appium.Infrastructure.Tests
{
    public class POM_LandingPage
    {
        private readonly AndroidDriver _driver;
        private readonly TimeSpan _defaultTimeout;

        // Constructor initializes the driver and sets a default timeout for element searches.
        public POM_LandingPage(AndroidDriver driver, TimeSpan? defaultTimeout = null)
        {
            _driver = driver ?? throw new ArgumentNullException(nameof(driver));
            _defaultTimeout = defaultTimeout ?? TimeSpan.FromSeconds(5);
        }

        // -------------------------
        // State (current company block)
        // -------------------------

        private string? _companyBlockAriaLabel; // State variable to track the currently defined company block by its aria-label inner text.

        // Cached elements – refreshed via Define methods and accessed via Getters. This allows for more efficient access after initial definition while still supporting dynamic content.
        private IWebElement? _professionalExperienceBlock;
        private IWebElement? _companyBlock;
        private IWebElement? _buttonChooseWorkDescription;
        private IWebElement? _buttonShortDetails;
        private IWebElement? _buttonLongStory;
        private IWebElement? _buttonHideDescription;
        private IWebElement? _workStoryHeading;
        private IWebElement? _certIdentifier;


        // HELP FUNCTIONS SECTION

        // -------------------------
        // Mandatory: All searches for elements that should be present. Element absence need check via WaitPresent.
        // -------------------------

        public IWebElement WaitPresent(By by, TimeSpan? _defaultTimeout)
        {
            if (by == null)
                throw new ArgumentNullException(nameof(by));

            var wait = new WebDriverWait(_driver, TimeSpan.FromMilliseconds(3000))
            {
                PollingInterval = TimeSpan.FromMilliseconds(500)
            };

            wait.IgnoreExceptionTypes(
                typeof(NoSuchElementException),
                typeof(StaleElementReferenceException)
            );

            return wait.Until(driverInstance =>
            {
                try
                {
                    var webElement = driverInstance.FindElement(by);
                    return webElement; // no Displayed check
                }
                catch (NoSuchElementException)
                {
                    return null;
                }
                catch (StaleElementReferenceException)
                {
                    return null;
                }
            })!;
        }

        // Waits for a child element to be present within a parent element defined by parentFactory. This is useful for elements
        // that are only present within a specific context (in my case company block).
        private IWebElement? WaitPresentWithin(By parentBy, By childBy, TimeSpan? timeout = null)
        {
            if (parentBy == null) throw new ArgumentNullException(nameof(parentBy));
            if (childBy == null) throw new ArgumentNullException(nameof(childBy));

            var effectiveTimeout = timeout ?? TimeSpan.FromMilliseconds(2000);

            var wait = new WebDriverWait(_driver, effectiveTimeout)
            {
                PollingInterval = TimeSpan.FromMilliseconds(500)
            };

            wait.IgnoreExceptionTypes(
                typeof(NoSuchElementException),
                typeof(StaleElementReferenceException)
            );

            try
            {
                return wait.Until(_ =>
                {
                    // presence only: no Displayed checks
                    var parent = _driver.FindElement(parentBy);
                    var child = parent.FindElement(childBy);
                    return child;
                });
            }
            catch (WebDriverTimeoutException)
            {
                return null;
            }
        }

        // Checks if the element is visible (Displayed == true). By default it scrolls before reading visibility.
        // Fuction prerequisite: element should be present (use WaitPresent or WaitPresentWithin before calling IsVisible).
        public bool IsVisible(IWebElement element)
        {
            var wait = new WebDriverWait(_driver, TimeSpan.FromMilliseconds(3000));
            wait.PollingInterval = TimeSpan.FromMilliseconds(500);

            if (element != null)
            {
                try
                {
                    ScrollIntoView(element);
                    Thread.Sleep(TimeSpan.FromMilliseconds(700));
                    return wait.Until(_driver => element.Displayed);
                }
                catch (StaleElementReferenceException)
                {
                    return false;
                }
                catch (NoSuchElementException)
                {
                    return false;
                }
                catch (TimeoutException)
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }
     
        // Scroll & visibility helpers (JS only). Brings the element into view via JavaScript (no manual swipes). Safe to call repeatedly.
        private void ScrollIntoView(IWebElement element)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));

            // AndroidDriver implements IJavaScriptExecutor in web context.
            if (_driver is not IJavaScriptExecutor js)
                throw new InvalidOperationException("Driver does not support JavaScript execution in the current context.");

            try
            {
                js.ExecuteScript("arguments[0].scrollIntoView({block:'center', inline:'nearest'});", element);
                _driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(1); // Short implicit wait after scroll - for Demo purposes.
            }
            catch (StaleElementReferenceException)
            {
                // Caller should re-define element if DOM changed.
            }
        }

        // Checks if the element is visible (Displayed == true) and handles common exceptions.
        public bool IsElementVisible(IWebElement element)
        {
            try
            {
                return element.Displayed;
            }
            catch (StaleElementReferenceException)
            {
                return false;
            }
            catch (NoSuchElementException)
            {
                return false;
            }
        }

        // Ensures element is visible (scrolls + validates) and then clicks.
        private void ClickVisible(IWebElement element, string? elementNameForError = null)
        {
            if (element == null)
                throw new InvalidOperationException($"{elementNameForError ?? "Element"} is null.");

            if (!IsVisible(element))
                throw new InvalidOperationException($"{elementNameForError ?? "Element"} is present but not visible (Displayed == false).");

            element.Click();
            Thread.Sleep(TimeSpan.FromMilliseconds(1500)); // Short implicit wait after click to allow for any immediate DOM updates.
        }

        // Simple CSS escape for double quotes in attribute values.
        private static string CssEscapeAttrValue(string value) => value.Replace("\"", "\\\""); // Simple CSS escape for double quotes in attribute values.

        // Validates that company block context is defined before accessing related elements.
        private void EnsureCompanyBlockDefined()
        {
            if (string.IsNullOrWhiteSpace(_companyBlockAriaLabel))
                throw new InvalidOperationException("Company block is not defined. Define Company Experience (blockName) first.");
        }


        // ********* WEB ELEMENTS DEFINITIONS AND ACTIONS SECTION **********

        // -------------------------
        // By Paths for Locators
        // -------------------------

        // Company block By Path.
        private By ProfessionalExperienceBlockBy
        {
            get
            {
                return By.CssSelector("[aria-label='Professional Experience']");
            }
        }

        // Company block By Path.
        private By CompanyBlockBy
        {
            get
            {
                EnsureCompanyBlockDefined();
                return By.CssSelector($"section.expCard[aria-label='{CssEscapeAttrValue(_companyBlockAriaLabel!)}']");
            }
        }

        // *** All next By Path are relative to the company block defined by aria-label, ensuring we target the correct instance on the page ***

        // The Short Details button By Path.
        private By ChooseWorkDescriptionBy
        {
            get
            {
                EnsureCompanyBlockDefined();
                return By.XPath(
                    ".//button[contains(@class,'expToggle') and " +
                    "(@aria-label='Choose work description' or normalize-space(.)='Choose work description' or @aria-controls)]"
                );
            }
        }

        // The Short Details button By Path.
        private By ShortDetailsBy
        {
            get
            {
                EnsureCompanyBlockDefined();
                return By.XPath(".//button[@role='menuitem' and normalize-space(.)='Short Details']");
            }
        }

        // The Long Story button By Path.
        private By LongStoryBy
        {
            get
            {
                EnsureCompanyBlockDefined();
                return By.XPath(".//button[@role='menuitem' and normalize-space(.)='Long Story']");
            }
        }

        // The Hide Description button By Path.
        private By HideDescriptionBy
        {
            get
            {
                EnsureCompanyBlockDefined();
                return By.XPath(".//button[@role='menuitem' and normalize-space(.)='Hide description']");
            }
        }

        // The Work Story header By Path.
        private By WorkStoryHeadingBy
        {
            get
            {
                EnsureCompanyBlockDefined();
                return By.CssSelector(".expBodyTitle");
            }
        }


        // -------------------------
        // Company experience block IWebElement definitions
        // -------------------------

        //  Defines professional experience block context by aria-label.
        private void ProfessionalExperienceBlock()
        {
            _professionalExperienceBlock = WaitPresent(ProfessionalExperienceBlockBy, _defaultTimeout);
        }

        // Defines current company experience block context. This is the root element for all related elements inside that block.
        private void CompanyExperienceBlock(string blockName)
        {
            if (string.IsNullOrWhiteSpace(blockName))
                throw new ArgumentException("Block name is required.", nameof(blockName));

            _companyBlockAriaLabel = blockName.Trim();
            _companyBlock = WaitPresent(CompanyBlockBy, _defaultTimeout);
        }

        // Defines "Choose work description" button.
        private void DefineChooseWorkDescriptionButton()
        {
            EnsureCompanyBlockDefined();
            _buttonChooseWorkDescription = WaitPresentWithin(CompanyBlockBy, ChooseWorkDescriptionBy);
        }

        // Defines "Short Details" button from the dropdown menu.
        private void DefineShortDetailsButton()
        {
            EnsureCompanyBlockDefined();
            _buttonShortDetails = WaitPresentWithin(CompanyBlockBy, ShortDetailsBy);
        }

        // Defines "Long Story" button from the dropdown menu.
        private void DefineLongStoryButton()
        {
            EnsureCompanyBlockDefined();
            _buttonLongStory = WaitPresentWithin(CompanyBlockBy, LongStoryBy);
        }

        // Defines "Hide Description" button from the dropdown menu.
        private void DefineHideDescriptionButton()
        {
            EnsureCompanyBlockDefined();
            _buttonHideDescription = WaitPresentWithin(CompanyBlockBy, HideDescriptionBy);
        }

        // Defines Work Story header element, which is the main identifier of the work story visibility.
        private void GetWorkStoryHeader()
        {
            EnsureCompanyBlockDefined();
            _workStoryHeading = WaitPresentWithin(CompanyBlockBy, WorkStoryHeadingBy);
        }


        // -------------------------
        // Experience Blocks, Buttons, and Headers text "Getters" functions
        // -------------------------

        // Gets the professional experience block element, ensuring it's present and scrolled into view.
        public IWebElement GetProfessionalExperienceBlock
        {
            get
            {
                ProfessionalExperienceBlock();
                IsVisible(_professionalExperienceBlock!);
                return _professionalExperienceBlock!;
            }
        }

        // Gets the current company experience block element, ensuring it's present and scrolled into view.
        public IWebElement GetCompanyExperienceBlock(string CompanyBlockName)
        {
          CompanyExperienceBlock(CompanyBlockName);
          IsVisible(_companyBlock!);
          return _companyBlock!;
        }

        // Gets the "Choose work description" button element, ensuring it's present and scrolled into view.
        public IWebElement GetChooseWorkDescriptionButton
        {
            get
            {
                DefineChooseWorkDescriptionButton();
                IsVisible(_buttonChooseWorkDescription!);
                return _buttonChooseWorkDescription!;
            }
        }

        // Gets the "Short Details" button element, ensuring it's present and scrolled into view.
        public IWebElement? GetShortDetailsButton
        {
            get
            {
                DefineShortDetailsButton();

                if (_buttonShortDetails == null)
                    return null;

                IsVisible(_buttonShortDetails);

                return _buttonShortDetails;
            }
        }

        // Gets the "Long Story" button element, ensuring it's present and scrolled into view.
        public IWebElement? GetLongStoryButton
        {
            get
            {
                DefineLongStoryButton();

                if (_buttonLongStory == null)
                    return null;

                IsVisible(_buttonLongStory);

                return _buttonLongStory;
            }
        }

        // Gets the "Hide Description" button element, ensuring it's present and scrolled into view.
        public IWebElement? GetHideDescriptionButton
        {
            get
            {
                DefineHideDescriptionButton();
                if (_buttonHideDescription == null)
                    return null;
                return _buttonHideDescription!;
            }
        }

        public bool IsWorkStoryHeaderVisible()
        {
            EnsureCompanyBlockDefined();
            GetWorkStoryHeader();
            return IsElementVisible(_workStoryHeading!);
        }

        // Gets the text of the Work Story header if visible, otherwise returns null.
        public string? GetWorkStoryHeaderText()
        {
            EnsureCompanyBlockDefined();
            GetWorkStoryHeader();
            // Spec: bring focus before checking visibility
            if (IsVisible(_workStoryHeading!) == false) 
                return null;

            return _workStoryHeading!.Text?.Trim();
        }


        // -------------------------
        // Company experience block IWebElement actions (buttons clicks)
        // -------------------------

        // Clicks "Choose work description" button after ensuring it's defined and visible.
        public void ClickChooseWorkDescription()
        {
            EnsureCompanyBlockDefined();
            ClickVisible(_buttonChooseWorkDescription!, nameof(_buttonChooseWorkDescription));
        }

        // Clicks "Short Details" button after ensuring it's defined and visible.
        public void ClickShortDetailsButton()
        {
            EnsureCompanyBlockDefined();
            ClickVisible(_buttonShortDetails!, nameof(_buttonShortDetails));
        }

        // Clicks "Long Story" button after ensuring it's defined and visible.
        public void ClickLongStoryButton()
        {
            EnsureCompanyBlockDefined();
            ClickVisible(_buttonLongStory!, nameof(_buttonLongStory));
        }

        // Clicks "Hide Description" button after ensuring it's defined and visible.
        public void ClickHideDescriptionButton()
        {
            EnsureCompanyBlockDefined();
            ClickVisible(_buttonHideDescription!, nameof(_buttonHideDescription));
        }


        // -------------------------
        // Certificates section
        // -------------------------

        public void DefineCertificateLocation(string certificateName, TimeSpan? timeout = null)
        {
            if (string.IsNullOrWhiteSpace(certificateName))
                throw new ArgumentException("Certificate name is required.", nameof(certificateName));

            _certIdentifier = WaitPresent(
                By.XPath($"//*[contains(concat(' ', normalize-space(@class), ' '), ' certLink ') and normalize-space(.)=certificateName]"),
                timeout);
        }

        public void ClickOnCertificateLink()
        {
            if (_certIdentifier == null)
                throw new InvalidOperationException("Certificate element is not defined. Call DefineCertificateLocation(certificateName) first.");

            ClickVisible(_certIdentifier, nameof(_certIdentifier));
        }

        public void CloseCertificate()
        {
            // Modal present
            var certModal = WaitPresent(By.CssSelector(".certModal"), TimeSpan.FromSeconds(5));
            if (!IsVisible(certModal))
                throw new InvalidOperationException("Certificate modal is present but not visible.");

            // CLOSE button present (search via WaitPresent only)
            var closeButton = WaitPresent(By.XPath("//div[contains(@class,'certModal')]//*[@role='button' and normalize-space(.)='CLOSE']"),
                TimeSpan.FromSeconds(5));

            ClickVisible(closeButton, "Certificate CLOSE button");
        }
    }
}
