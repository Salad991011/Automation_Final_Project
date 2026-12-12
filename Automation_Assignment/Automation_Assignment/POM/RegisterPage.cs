using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    /// <summary>
    /// Page Object Model for the EduShop Registration page (<c>/register</c>),
    /// encapsulating form locators, customer signup flows, and validation/stress probes.
    /// </summary>
    public class RegisterPage : BasePage
    {
        #region Locators

        private static readonly By FirstNameInput = By.XPath("//input[@placeholder='John']");
        private static readonly By LastNameInput = By.XPath("//input[@placeholder='Doe']");
        private static readonly By EmailInput = By.XPath("//input[@placeholder='you@university.edu']");
        private static readonly By PasswordInput = By.XPath("//input[@formcontrolname='password']");
        private static readonly By ConfirmPasswordInput = By.XPath("//input[@formcontrolname='confirmPassword']");
        private static readonly By CreateAccountButton = By.XPath("//button[@type='submit']");
        private static readonly By SignInLink = By.XPath("//a[@class='text-primary fw-semibold']");

        private static readonly By FormFeedbackMessages =
            By.XPath("//div[contains(@class,'invalid-feedback') or contains(@class,'alert-danger') or contains(@class,'text-danger')]");

        #endregion

        public RegisterPage(IWebDriver? driver = null) : base(driver) { }

        #region Navigation & Field Actions

        /// <summary>
        /// Navigates to the registration route and waits for the form inputs to render.
        /// </summary>
        public void NavigateToRegister(string registerUrl = "") =>
            NavigateAndWait(
                string.IsNullOrWhiteSpace(registerUrl) ? GlobalConstants.RegisterUrl : registerUrl,
                FirstNameInput);

        public void EnterFirstName(string firstName) => EnterText(FirstNameInput, firstName);
        public void EnterLastName(string lastName) => EnterText(LastNameInput, lastName);
        public void EnterEmail(string email) => EnterText(EmailInput, email);
        public void EnterPassword(string password) => EnterText(PasswordInput, password);
        public void EnterConfirmPassword(string confirmPassword) => EnterText(ConfirmPasswordInput, confirmPassword);
        public void ClickCreateAccount() => Click(CreateAccountButton);
        public bool TryClickCreateAccount() => TryClickIfEnabled(CreateAccountButton);
        public void ClickSignInLink() => Click(SignInLink);

        #endregion

        #region Composite Workflows

        /// <summary>
        /// Populates all registration inputs and submits the form expecting an enabled submit button.
        /// </summary>
        public void RegisterCustomer(
            string firstName,
            string lastName,
            string email,
            string password,
            string confirmPassword)
        {
            FillRegistrationForm(firstName, lastName, email, password, confirmPassword);
            ClickCreateAccount();
        }

        /// <summary>
        /// Populates all registration inputs with an adversarial or boundary payload and clicks
        /// submit only if client-side validation leaves the button enabled.
        /// </summary>
        public void AttemptRegistrationProbe(
            string firstName,
            string lastName,
            string email,
            string password,
            string confirmPassword)
        {
            FillRegistrationForm(firstName, lastName, email, password, confirmPassword);
            TryClickCreateAccount();
        }

        private void FillRegistrationForm(
            string firstName,
            string lastName,
            string email,
            string password,
            string confirmPassword)
        {
            EnterFirstName(firstName);
            EnterLastName(lastName);
            EnterEmail(email);
            EnterPassword(password);
            EnterConfirmPassword(confirmPassword);
        }

        #endregion

        #region State & Validation Queries

        /// <summary>
        /// Waits until the browser redirects from <c>/register</c> back to the home catalog URL.
        /// </summary>
        public bool IsRedirectedToHome(string baseUrl = GlobalConstants.BaseUrl)
        {
            return CommonMethods.CreateWait(Driver).Until(drv =>
            {
                string currentUrl = drv.Url.TrimEnd('/');
                string expectedBase = baseUrl.TrimEnd('/');
                return currentUrl.Equals(expectedBase, StringComparison.OrdinalIgnoreCase)
                    || currentUrl.StartsWith(expectedBase + "/#", StringComparison.OrdinalIgnoreCase)
                    || currentUrl.StartsWith(expectedBase + "/home", StringComparison.OrdinalIgnoreCase);
            });
        }

        /// <summary>
        /// Returns true if the browser remains on the <c>/register</c> route with the form visible.
        /// </summary>
        public bool IsStillOnRegisterPage()
        {
            try
            {
                return Driver.Url.Contains("/register", StringComparison.OrdinalIgnoreCase)
                    && IsDisplayed(FirstNameInput);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Verifies that core registration inputs and submit button remain displayed and responsive.
        /// </summary>
        public bool IsFormResponsiveAndIntact() =>
            AreControlsResponsive(FirstNameInput, EmailInput, CreateAccountButton);

        /// <summary>
        /// Collects all visible inline validation or server alert messages currently shown on the form.
        /// </summary>
        public List<string> GetDisplayedFeedbackMessages()
        {
            try
            {
                return Driver.FindElements(FormFeedbackMessages)
                    .Where(el => el.Displayed)
                    .Select(el => el.Text.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        #endregion
    }
}