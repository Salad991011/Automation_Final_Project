using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    /// <summary>
    /// Page Object Model for the EduShop Login page (<c>/login</c>), encapsulating
    /// authentication locators, positive/negative login flows, and session teardown.
    /// </summary>
    public class LoginPage : BasePage
    {
        #region Locators

        private static readonly By EmailInput = By.XPath("//input[@placeholder='you@example.com']");
        private static readonly By PasswordInput = By.XPath("//input[@placeholder='••••••••']");
        private static readonly By SubmitLoginButton = By.XPath("//button[@type='submit']");
        private static readonly By ErrorMessageElement = By.XPath("//div[@class='alert alert-danger alert-dismissible']");
        private static readonly By LogoutButtonOrLink = By.XPath("//a[@class='dropdown-item text-danger']");
        private static readonly By UserDropdownToggle =
            By.XPath("//li[contains(@class,'dropdown')]//a[contains(@class,'dropdown-toggle')]");
        private static readonly By InlineFeedbackLocator = By.XPath("//div[contains(@class,'invalid-feedback')]");
        #endregion

        public LoginPage(IWebDriver? driver = null) : base(driver) { }

        #region Navigation & Field Actions

        /// <summary>
        /// Navigates to the login route and waits until the email input is visible.
        /// </summary>
        public void NavigateToLogin(string loginUrl = "") =>
            NavigateAndWait(
                string.IsNullOrWhiteSpace(loginUrl) ? GlobalConstants.LoginUrl : loginUrl,
                EmailInput);

        public void EnterEmail(string email) => EnterText(EmailInput, email);
        public void EnterPassword(string password) => EnterText(PasswordInput, password);
        public void ClickLogin() => Click(SubmitLoginButton);
        public bool TryClickLogin() => TryClickIfEnabled(SubmitLoginButton);

        #endregion

        #region Composite Workflows

        /// <summary>
        /// Enters credentials and clicks the login submit button.
        /// </summary>
        public void LoginAs(string email, string password)
        {
            FillCredentials(email, password);
            ClickLogin();
        }

        /// <summary>
        /// Populates credentials with an adversarial or boundary payload and clicks submit
        /// only if client-side validation leaves the button enabled.
        /// </summary>
        public void AttemptLoginProbe(string email, string password)
        {
            FillCredentials(email, password);
            TryClickLogin();
        }

        /// <summary>
        /// Logs out the currently authenticated user via the top navbar dropdown if present,
        /// falling back to clearing client-side auth storage if an overflow payload breaks navbar layout.
        /// </summary>
        public void LogoutIfPresent()
        {
            try
            {
                CommonMethods.ClickElement(Driver, UserDropdownToggle, timeoutSeconds: 3);
                CommonMethods.ClickElement(Driver, LogoutButtonOrLink, timeoutSeconds: 3);
                CommonMethods.WaitForVisible(Driver, EmailInput, timeoutSeconds: 5);
            }
            catch
            {
                try
                {
                    ((IJavaScriptExecutor)Driver).ExecuteScript(
                        "window.localStorage.clear(); window.sessionStorage.clear();");
                }
                catch
                {
                    // Ignore if driver is currently on an error or blank page
                }
            }
        }

        private void FillCredentials(string email, string password)
        {
            EnterEmail(email);
            EnterPassword(password);
        }

        #endregion

        #region State & Validation Queries

        /// <summary>
        /// Returns true when the server-side authentication error banner is displayed.
        /// </summary>
        public bool IsErrorMessageDisplayed() =>
            !string.IsNullOrEmpty(GetErrorMessage());

        /// <summary>
        /// Reads and trims the alert banner message displayed after a failed login attempt.
        /// </summary>
        public string GetErrorMessage() => GetText(ErrorMessageElement, timeoutSeconds: 5);

        /// <summary>
        /// Returns true when the authenticated user dropdown toggle is visible in the navbar.
        /// </summary>
        public bool IsUserLoggedIn() => IsDisplayed(UserDropdownToggle);

        /// <summary>
        /// Verifies that core login inputs and the submit button remain displayed and responsive.
        /// </summary>
        public bool IsFormResponsiveAndIntact() =>
            AreControlsResponsive(EmailInput, PasswordInput, SubmitLoginButton);
        /// <summary>
        /// Collects all visible inline <c>.invalid-feedback</c> validation messages on the login form.
        /// </summary>
        public string GetInlineValidationMessages()
        {
            try
            {
                var messages = Driver.FindElements(InlineFeedbackLocator)
                    .Where(el => el.Displayed)
                    .Select(el => el.Text.Trim())
                    .Where(text => !string.IsNullOrWhiteSpace(text))
                    .Distinct();

                return string.Join(" | ", messages);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Waits up to 5 seconds for successful login redirection back to the home catalog URL.
        /// </summary>
        public bool IsRedirectedToHome(string homeUrl = "")
        {
            string expected = (string.IsNullOrWhiteSpace(homeUrl) ? GlobalConstants.HomePageUrl : homeUrl).TrimEnd('/');
            try
            {
                return CommonMethods.CreateWait(Driver, timeoutSeconds: 5).Until(drv =>
                    string.Equals(drv.Url.TrimEnd('/'), expected, StringComparison.OrdinalIgnoreCase));
            }
            catch (WebDriverTimeoutException)
            {
                return false;
            }
        }
        #endregion
    }
}