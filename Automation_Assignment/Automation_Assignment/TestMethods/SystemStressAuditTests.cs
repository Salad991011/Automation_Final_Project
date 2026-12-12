using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using AventStack.ExtentReports;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenQA.Selenium;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// Unified adversarial, security, encoding, database-parity, and UI-hygiene stress audit across
    /// SEL-01 (Login), SEL-02 (Registration), SEL-03 (Catalog &amp; Search), SEL-04 (Category Filter),
    /// SEL-05 (Add to Cart), and SEL-06 (Cart Quantity API &amp; Stock/Boundary Validation).
    /// Collects all reproducible bugs without aborting early, attaches per-defect failure screenshots,
    /// and exports them to <c>CatalogTestData.xlsx -> DiscoveredBugs</c>.
    /// </summary>
    [TestClass]
    public class SystemStressAuditTests
    {
        [TestMethod]
        [TestCategory("SEL-01")]
        [TestCategory("SEL-02")]
        [TestCategory("SEL-03")]
        [TestCategory("SEL-04")]
        [TestCategory("SEL-05")]
        [TestCategory("SEL-06")]
        [TestCategory("AdversarialAudit")]
        public void Audit_SEL01_To_SEL06_ForLoggableDefects()
        {
            ExtentReportManager.CreateTest(
                $"Audit: {nameof(Audit_SEL01_To_SEL06_ForLoggableDefects)}",
                "Runs unified adversarial, DB-parity, and cart/API stress audit across SEL-01..SEL-06, captures per-defect screenshots, and exports to DiscoveredBugs.");

            string activeStage = nameof(Audit_SEL01_To_SEL06_ForLoggableDefects);

            try
            {
                IWebDriver driver = ManageDriver.driver
                    ?? throw new InvalidOperationException("WebDriver is not initialized.");

                var registerPage = new RegisterPage(driver);
                var loginPage = new LoginPage(driver);
                var homePage = new HomePage(driver);
                var cartPage = new CartPage(driver);

                var allDefects = new List<DiscoveredDefectRecord>();

                // 1. SEL-02 Audit: Registration form boundary, XSS, SQLi & buffer-overflow stress
                activeStage = "SEL-02 (Registration Audit)";
                ExtentReportManager.LogInfo($"Starting {activeStage} with {GlobalConstants.SharedAdversarialVectors.Count} vector(s).");
                loginPage.LogoutIfPresent();
                List<DiscoveredDefectRecord> regDefects = AdversarialAuditHelper.RunVectorAudit(
                    driver,
                    moduleTag: "SEL-02 (Registration)",
                    vectors: GlobalConstants.SharedAdversarialVectors,
                    executeAction: vector =>
                    {
                        registerPage.NavigateToRegister(GlobalConstants.RegisterUrl);
                        string probeEmail = $"probe_{vector.VectorId.ToLowerInvariant()}_{Guid.NewGuid():N}@university.edu";
                        registerPage.AttemptRegistrationProbe(
                            firstName: vector.Payload,
                            lastName: "AuditProbe",
                            email: probeEmail,
                            password: GlobalConstants.DefaultValidPassword,
                            confirmPassword: GlobalConstants.DefaultValidPassword);
                    },
                    evaluateDomainDefect: vector =>
                    {
                        if (!registerPage.IsFormResponsiveAndIntact() && registerPage.IsStillOnRegisterPage())
                        {
                            return "Registration form became unresponsive or froze after input.";
                        }

                        bool isInvalidOrOverflowName = string.IsNullOrWhiteSpace(vector.Payload)
                            || vector.Payload.Length > 100;

                        if (isInvalidOrOverflowName && !registerPage.IsStillOnRegisterPage())
                        {
                            bool overflowed = HasHorizontalViewportOverflow(driver, out long scrollWidth, out long innerWidth);
                            string layoutNote = overflowed
                                ? $" AND broke navbar layout (scrollWidth={scrollWidth}px vs viewport={innerWidth}px)."
                                : ".";

                            return $"Accepted invalid/overflow FirstName (len={vector.Payload.Length}) and created an account{layoutNote}";
                        }

                        return null;
                    });
                RecordDefectsWithCurrentScreen(driver, regDefects, allDefects);

                // 2. SEL-01 Audit: Login auth-bypass, XSS, Unicode & overflow stress
                activeStage = "SEL-01 (Login Audit)";
                ExtentReportManager.LogInfo($"Starting {activeStage} with {GlobalConstants.SharedAdversarialVectors.Count} vector(s).");
                loginPage.LogoutIfPresent();
                List<DiscoveredDefectRecord> loginDefects = AdversarialAuditHelper.RunVectorAudit(
                    driver,
                    moduleTag: "SEL-01 (Login)",
                    vectors: GlobalConstants.SharedAdversarialVectors,
                    executeAction: vector =>
                    {
                        loginPage.NavigateToLogin(GlobalConstants.LoginUrl);
                        loginPage.AttemptLoginProbe(email: vector.Payload, password: vector.Payload);
                    },
                    evaluateDomainDefect: vector =>
                    {
                        if (loginPage.IsUserLoggedIn())
                        {
                            return $"CRITICAL Auth Bypass: Logged in using adversarial payload '{vector.Category}'.";
                        }

                        if (!loginPage.IsFormResponsiveAndIntact())
                        {
                            return "Login form controls became unresponsive or disappeared after payload.";
                        }

                        return null;
                    });
                RecordDefectsWithCurrentScreen(driver, loginDefects, allDefects);

                // 3. SEL-03 Audit: Live catalog thumbnail integrity + adversarial search stress
                activeStage = "SEL-03 (Catalog & Search Audit)";
                ExtentReportManager.LogInfo($"Starting {activeStage}.");
                List<LoginCredentialRecord> actors = CatalogAssistant.EnsureAndGetActiveUsers();
                LoginCredentialRecord actor = actors.First();

                TestSessionHelper.EnsureAuthenticatedActor(
                    driver,
                    loginPage,
                    string.Empty,
                    actor.Email,
                    actor.Password,
                    "[AUDIT-SEL03/04/05/06]");

                homePage.NavigateToHome(GlobalConstants.HomePageUrl);
                List<string> brokenImages = homePage.GetBrokenProductImageSources();
                if (brokenImages.Count > 0)
                {
                    var imgDefect = new DiscoveredDefectRecord
                    {
                        BugId = "TEMP",
                        Module = "SEL-03 (Catalog UI)",
                        VectorId = "IMG-01",
                        Category = "BrokenProductThumbnails",
                        PayloadPreview = "GET / (Home Catalog Grid)",
                        ExpectedBehavior = "All visible product cards must render valid loaded images (naturalWidth > 0)",
                        ActualSymptom = $"Found {brokenImages.Count} broken product image(s): {string.Join("; ", brokenImages.Take(5))}",
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    };
                    RecordDefectsWithCurrentScreen(driver, new[] { imgDefect }, allDefects);
                }

                List<DiscoveredDefectRecord> searchDefects = AdversarialAuditHelper.RunVectorAudit(
                    driver,
                    moduleTag: "SEL-03 (ProductSearch)",
                    vectors: GlobalConstants.SharedAdversarialVectors,
                    executeAction: vector =>
                    {
                        homePage.NavigateToHome(GlobalConstants.HomePageUrl);
                        string beforeCounter = homePage.GetCounterRawText();
                        homePage.SearchProduct(vector.Payload);
                        homePage.WaitForSearchSettled("Empty", beforeCounter);
                    },
                    evaluateDomainDefect: vector =>
                    {
                        if (!homePage.IsSearchBarResponsiveAndIntact())
                        {
                            return "Hero search bar froze or disappeared after query.";
                        }

                        if (string.IsNullOrWhiteSpace(vector.Payload))
                        {
                            return null;
                        }

                        int displayedCards = homePage.GetDisplayedProductCardCount();
                        int reportedCount = homePage.GetReportedProductsCount();

                        if (displayedCards > 0 || reportedCount > 0)
                        {
                            return $"Unescaped query bug: '{vector.Category}' returned {displayedCards} card(s) (counter reported: {reportedCount}) instead of 0.";
                        }

                        return null;
                    });
                RecordDefectsWithCurrentScreen(driver, searchDefects, allDefects);

                // 4. SEL-04 Audit: Database vs. Category Dropdown parity + tampered category option stress
                activeStage = "SEL-04 (Category & DB Parity Audit)";
                ExtentReportManager.LogInfo($"Starting {activeStage}.");
                homePage.NavigateToHome(GlobalConstants.HomePageUrl);
                var parityDefects = new List<DiscoveredDefectRecord>();
                AuditCategoryDatabaseParity(homePage, parityDefects);
                RecordDefectsWithCurrentScreen(driver, parityDefects, allDefects);

                List<DiscoveredDefectRecord> categoryFilterDefects = AdversarialAuditHelper.RunVectorAudit(
                    driver,
                    moduleTag: "SEL-04 (CategoryFilter)",
                    vectors: GlobalConstants.SharedAdversarialVectors,
                    executeAction: vector =>
                    {
                        homePage.NavigateToHome(GlobalConstants.HomePageUrl);
                        string beforeCounter = homePage.GetCounterRawText();
                        homePage.InjectAndSelectCustomCategory(vector.Payload);
                        homePage.WaitForCategoryFilterSettled(beforeCounter, expectedCount: 0);
                    },
                    evaluateDomainDefect: vector =>
                    {
                        if (!homePage.IsCategoryDropdownResponsiveAndIntact())
                        {
                            return "Category filter dropdown froze or disappeared after tampered option selection.";
                        }

                        if (string.IsNullOrWhiteSpace(vector.Payload))
                        {
                            return null;
                        }

                        int displayedCards = homePage.GetDisplayedProductCardCount();
                        int reportedCount = homePage.GetReportedProductsCount();

                        if (displayedCards > 0 || reportedCount > 0)
                        {
                            return $"Tampered category filter '{vector.Category}' returned {displayedCards} card(s) (counter reported: {reportedCount}) instead of 0.";
                        }

                        return null;
                    });
                RecordDefectsWithCurrentScreen(driver, categoryFilterDefects, allDefects);

                // 5 & 6. SEL-05 & SEL-06 Audit: Out-of-stock DOM bypass, stock-cap UI/API overflow, & PUT /api/cart/items/{id} tampering
                activeStage = "SEL-05 & SEL-06 (Cart Resilience Audit)";
                ExtentReportManager.LogInfo($"Starting {activeStage}.");
                AuditCartResilience(driver, homePage, cartPage, actor.Email, allDefects);

                activeStage = "ExportAndAssertZeroDefects";
                AdversarialAuditHelper.ExportAndAssertZeroDefects(allDefects, "SEL-01 to SEL-06 Stress Audit");
                loginPage.LogoutIfPresent();
                ExtentReportManager.LogPass("SEL-01 to SEL-06 Stress Audit completed with 0 defects.");
            }
            catch (AssertFailedException ex)
            {
                // Individual defect screenshots were already captured on each defect's screen; log summary failure without taking a post-logout screenshot
                ExtentReportManager.LogWarning($"{activeStage} finished with {ex.GetType().Name}: {ex.Message}");
                throw;
            }
            catch (Exception ex)
            {
                ExtentReportManager.LogFailureWithScreenshot(
                    ManageDriver.driver,
                    activeStage,
                    $"{activeStage} failed with {ex.GetType().Name} - {ex.Message}");
                throw;
            }
        }

        private static void RecordDefectsWithCurrentScreen(
    IWebDriver driver,
    IEnumerable<DiscoveredDefectRecord> newlyFound,
    List<DiscoveredDefectRecord> allDefects)
        {
            foreach (DiscoveredDefectRecord defect in newlyFound)
            {
                defect.BugId = $"{GlobalConstants.BugIdPrefix}{allDefects.Count + 1:D2}";
                allDefects.Add(defect);

                ExtentTest defectNode = ExtentReportManager.CreateChildTest(
                    $"{defect.BugId} | {defect.VectorId} ({defect.Category})",
                    $"Module: {defect.Module}",
                    defect.Module.Split(' ')[0]);

                ExtentReportManager.LogInfo(
                    $"Payload: {defect.PayloadPreview} | Expected: {defect.ExpectedBehavior}",
                    defectNode);

                ExtentReportManager.LogFailureWithScreenshot(
                    driver,
                    $"{defect.BugId}_{defect.VectorId}",
                    defect.ActualSymptom,
                    defectNode);
            }
        }

        /// <summary>
        /// Probes SEL-05 &amp; SEL-06 cart integrity against out-of-stock Add button DOM tampering,
        /// inventory stock-cap UI/API overflow, minimum-quantity decrement bypasses, and direct
        /// <c>PUT /api/cart/items/{productId}</c> API requests with zero, negative, and over-stock quantities.
        /// </summary>
        private static void AuditCartResilience(
            IWebDriver driver,
            HomePage homePage,
            CartPage cartPage,
            string actorEmail,
            List<DiscoveredDefectRecord> defects)
        {
            List<DbProductRecord> activeProducts = DatabaseHelper.GetActiveProductsByCategory(null);

            cartPage.NavigateToCart();
            cartPage.ClearCartIfNotEmpty();

            // Probe A (CART-SEC-01): Force-enable disabled 'Add' button on an out-of-stock product (Stock == 0)
            DbProductRecord? outOfStock = activeProducts.FirstOrDefault(p => p.IsActive && p.Stock <= 0);
            if (outOfStock != null)
            {
                homePage.NavigateToHome();
                homePage.ForceEnableAndClickAddByTitle(outOfStock.Name);

                var wait = CommonMethods.CreateWait(driver, timeoutSeconds: 3);
                try
                {
                    wait.Until(_ => DatabaseHelper.GetPersistedCartItemsForUser(actorEmail)
                        .Any(c => string.Equals(c.ProductName, outOfStock.Name, StringComparison.OrdinalIgnoreCase)));
                }
                catch (WebDriverTimeoutException)
                {
                    // Expected when backend properly rejects out-of-stock add requests
                }

                List<DbCartItemRecord> dbCart = DatabaseHelper.GetPersistedCartItemsForUser(actorEmail);
                if (dbCart.Any(c => string.Equals(c.ProductName, outOfStock.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    var sec01 = new DiscoveredDefectRecord
                    {
                        BugId = "TEMP",
                        Module = "SEL-05 (ShoppingCart)",
                        VectorId = "CART-SEC-01",
                        Category = "OutOfStockServerBypass",
                        PayloadPreview = $"Force-enabled Add click on '{outOfStock.Name}' (Stock={outOfStock.Stock})",
                        ExpectedBehavior = "Backend must reject adding out-of-stock (Stock <= 0) items to CartItems",
                        ActualSymptom = $"Out-of-stock product '{outOfStock.Name}' (Stock={outOfStock.Stock}) was persisted into PostgreSQL CartItems after DOM button re-enablement.",
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    };
                    RecordDefectsWithCurrentScreen(driver, new[] { sec01 }, defects);
                }

                cartPage.NavigateToCart();
                cartPage.ClearCartIfNotEmpty();
            }

            // Probe B, C & D (CART-SEC-02, CART-UI-01, CART-SEC-03, QTY-SEC-01..03): Low-stock inventory cap,
            // min-quantity decrement bypass, and direct PUT /api/cart/items/{id} invalid quantity probes
            DbProductRecord? lowStockProduct = activeProducts
                .Where(p => p.IsActive && p.Stock >= 2 && p.Stock <= 6)
                .OrderBy(p => p.Stock)
                .FirstOrDefault()
                ?? activeProducts
                    .Where(p => p.IsActive && p.Stock >= 1)
                    .OrderBy(p => p.Stock)
                    .FirstOrDefault();

            if (lowStockProduct != null)
            {
                homePage.NavigateToHome();
                homePage.AddProductToCartByTitle(lowStockProduct.Name);

                // Probe B: Force-click '-' at Quantity == 1
                cartPage.NavigateToCart();
                cartPage.ForceClickDecrementButton(lowStockProduct.Name);

                RenderedCartItem? afterDecrement = cartPage.GetRenderedCartItems()
                    .FirstOrDefault(i => string.Equals(i.Title, lowStockProduct.Name, StringComparison.OrdinalIgnoreCase));

                if (afterDecrement != null && (afterDecrement.Quantity <= 0 || afterDecrement.LineTotalPrice <= 0m))
                {
                    var sec02 = new DiscoveredDefectRecord
                    {
                        BugId = "TEMP",
                        Module = "SEL-05 (ShoppingCart)",
                        VectorId = "CART-SEC-02",
                        Category = "ZeroOrNegativeCartQuantity",
                        PayloadPreview = $"Force-clicked '-' at Qty=1 on '{lowStockProduct.Name}'",
                        ExpectedBehavior = "Cart line item quantity and line price must never drop to <= 0",
                        ActualSymptom = $"Cart line item '{lowStockProduct.Name}' reached Quantity={afterDecrement.Quantity}, LineTotal=${afterDecrement.LineTotalPrice:F2}.",
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    };
                    RecordDefectsWithCurrentScreen(driver, new[] { sec02 }, defects);
                }

                // Probe C: Increment up to Stock to verify UI '+' button disables at stock limit and server rejects Stock + 1
                cartPage.NavigateToCart();
                for (int step = 1; step < lowStockProduct.Stock; step++)
                {
                    if (cartPage.IsIncrementButtonEnabled(lowStockProduct.Name))
                    {
                        cartPage.IncrementProductQuantity(lowStockProduct.Name);
                    }
                }

                if (cartPage.IsIncrementButtonEnabled(lowStockProduct.Name))
                {
                    var ui01 = new DiscoveredDefectRecord
                    {
                        BugId = "TEMP",
                        Module = "SEL-06 (ShoppingCartUI)",
                        VectorId = "CART-UI-01",
                        Category = "PlusButtonNotDisabledAtStockLimit",
                        PayloadPreview = $"Stepped '{lowStockProduct.Name}' to Quantity={lowStockProduct.Stock} (AvailableStock={lowStockProduct.Stock})",
                        ExpectedBehavior = $"Cart '+' button must disable once Quantity == AvailableStock ({lowStockProduct.Stock})",
                        ActualSymptom = $"Cart '+' button remained enabled at Quantity={lowStockProduct.Stock}, allowing users to click past available inventory.",
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    };
                    RecordDefectsWithCurrentScreen(driver, new[] { ui01 }, defects);

                    try
                    {
                        cartPage.IncrementProductQuantity(lowStockProduct.Name);
                    }
                    catch
                    {
                        // Backend rejected exceeding stock cap
                    }

                    List<DbCartItemRecord> dbItems = DatabaseHelper.GetPersistedCartItemsForUser(actorEmail);
                    DbCartItemRecord? exceeded = dbItems.FirstOrDefault(c =>
                        string.Equals(c.ProductName, lowStockProduct.Name, StringComparison.OrdinalIgnoreCase) &&
                        c.Quantity > lowStockProduct.Stock);

                    if (exceeded != null)
                    {
                        var sec03 = new DiscoveredDefectRecord
                        {
                            BugId = "TEMP",
                            Module = "SEL-05 (ShoppingCart)",
                            VectorId = "CART-SEC-03",
                            Category = "CartQuantityExceedsAvailableStock",
                            PayloadPreview = $"Incremented '{lowStockProduct.Name}' beyond Stock={lowStockProduct.Stock}",
                            ExpectedBehavior = $"Cart quantity must be capped at available stock ({lowStockProduct.Stock})",
                            ActualSymptom = $"Cart persisted Quantity={exceeded.Quantity} for '{lowStockProduct.Name}' despite DB Stock={lowStockProduct.Stock}.",
                            DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                        };
                        RecordDefectsWithCurrentScreen(driver, new[] { sec03 }, defects);
                    }
                }

                // Probe D (SEL-06): Direct PUT /api/cart/items/{productId} with 0, -5, and Stock + 10
                var apiQuantityProbes = new (string VectorId, string Category, int Quantity)[]
                {
                    ("QTY-SEC-01", "ApiZeroQuantityAccepted", 0),
                    ("QTY-SEC-02", "ApiNegativeQuantityAccepted", -5),
                    ("QTY-SEC-03", "ApiOverStockQuantityAccepted", lowStockProduct.Stock + 10)
                };

                foreach (var probe in apiQuantityProbes)
                {
                    cartPage.NavigateToCart();
                    cartPage.ClearCartIfNotEmpty();
                    homePage.NavigateToHome();
                    homePage.AddProductToCartByTitle(lowStockProduct.Name);
                    cartPage.NavigateToCart();

                    CartQuantityApiResponse response =
                        cartPage.SendCartQuantityUpdateRequest(lowStockProduct.Id, probe.Quantity);

                    DbCartItemRecord? dbItem = DatabaseHelper.GetPersistedCartItemsForUser(actorEmail)
                        .FirstOrDefault(c => c.ProductId == lowStockProduct.Id);

                    if ((response.StatusCode >= 200 && response.StatusCode < 300) ||
                        (dbItem != null && dbItem.Quantity == probe.Quantity))
                    {
                        var qtySec = new DiscoveredDefectRecord
                        {
                            BugId = "TEMP",
                            Module = "SEL-06 (CartQuantityAPI)",
                            VectorId = probe.VectorId,
                            Category = probe.Category,
                            PayloadPreview = $"PUT /api/cart/items/{lowStockProduct.Id} {{ \"quantity\": {probe.Quantity} }} (Stock={lowStockProduct.Stock})",
                            ExpectedBehavior = "Endpoint must reject quantity <= 0 or quantity > Stock with HTTP 400",
                            ActualSymptom = $"Endpoint returned HTTP {response.StatusCode} and PostgreSQL CartItems persisted Quantity={dbItem?.Quantity ?? 0}.",
                            DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                        };
                        RecordDefectsWithCurrentScreen(driver, new[] { qtySec }, defects);
                    }
                }

                cartPage.NavigateToCart();
                cartPage.ClearCartIfNotEmpty();
            }
        }

        /// <summary>
        /// Compares PostgreSQL active category/product counts against the UI Category dropdown labels
        /// and initial "All Categories" catalog counter, logging any discrepancy as a defect.
        /// </summary>
        private static void AuditCategoryDatabaseParity(
            HomePage homePage,
            List<DiscoveredDefectRecord> defects)
        {
            List<DbCategorySummary> dbCategories = DatabaseHelper.GetActiveCategoriesWithCounts();
            List<CategoryDropdownOption> uiOptions = homePage.GetCategoryDropdownOptions()
                .Where(o => !string.IsNullOrWhiteSpace(o.Value))
                .ToList();

            int totalDbActiveProducts = dbCategories.Sum(c => c.ActiveProductCount);
            int uiInitialCounter = homePage.GetReportedProductsCount();

            if (uiInitialCounter >= 0 && uiInitialCounter != totalDbActiveProducts)
            {
                defects.Add(new DiscoveredDefectRecord
                {
                    BugId = $"{GlobalConstants.BugIdPrefix}{defects.Count + 1:D2}",
                    Module = "SEL-04 (CategoryDBParity)",
                    VectorId = "CAT-DB-01",
                    Category = "CatalogTotalVsDatabaseMismatch",
                    PayloadPreview = "SELECT COUNT(*) FROM \"Products\" WHERE \"IsActive\" = TRUE",
                    ExpectedBehavior = $"Initial 'All Categories' counter should match active DB products ({totalDbActiveProducts})",
                    ActualSymptom = $"UI counter reported {uiInitialCounter} products found, while PostgreSQL has {totalDbActiveProducts} active products across {dbCategories.Count} active categories.",
                    DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                });
            }

            foreach (DbCategorySummary dbCat in dbCategories)
            {
                CategoryDropdownOption? uiOpt = uiOptions.FirstOrDefault(o =>
                    string.Equals(o.Value, dbCat.Name, StringComparison.OrdinalIgnoreCase));

                if (uiOpt == null)
                {
                    defects.Add(new DiscoveredDefectRecord
                    {
                        BugId = $"{GlobalConstants.BugIdPrefix}{defects.Count + 1:D2}",
                        Module = "SEL-04 (CategoryDBParity)",
                        VectorId = "CAT-DB-02",
                        Category = "MissingCategoryInDropdown",
                        PayloadPreview = $"Category: {dbCat.Name}",
                        ExpectedBehavior = $"Active DB category '{dbCat.Name}' must appear in UI Category dropdown",
                        ActualSymptom = $"Category '{dbCat.Name}' exists in PostgreSQL (IsActive=true) but is missing from UI dropdown.",
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    });
                }
                else if (uiOpt.ParsedOptionCount.HasValue && uiOpt.ParsedOptionCount.Value != dbCat.ActiveProductCount)
                {
                    defects.Add(new DiscoveredDefectRecord
                    {
                        BugId = $"{GlobalConstants.BugIdPrefix}{defects.Count + 1:D2}",
                        Module = "SEL-04 (CategoryDBParity)",
                        VectorId = "CAT-DB-03",
                        Category = "CategoryDropdownCountMismatch",
                        PayloadPreview = $"Category: {dbCat.Name}",
                        ExpectedBehavior = $"Dropdown label count for '{dbCat.Name}' should equal DB active count ({dbCat.ActiveProductCount})",
                        ActualSymptom = $"Dropdown displayed '{uiOpt.Label}', while PostgreSQL returned {dbCat.ActiveProductCount} active products.",
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    });
                }
            }
        }

        private static bool HasHorizontalViewportOverflow(IWebDriver driver, out long scrollWidth, out long innerWidth)
        {
            var js = (IJavaScriptExecutor)driver;
            scrollWidth = Convert.ToInt64(js.ExecuteScript("return document.documentElement.scrollWidth;"));
            innerWidth = Convert.ToInt64(js.ExecuteScript("return window.innerWidth;"));
            return scrollWidth > innerWidth;
        }
    }
}