# EduShop Automated QA Suite (.NET 9 + Selenium WebDriver)

## 1. Workflow Execution & How the System Works

The framework follows a modular **Page Object Model (POM)** + **Data-Driven / Assistant** architecture using MSTest on **.NET 9**:

* **Assembly Lifecycle (`TestAssemblySetup`):** Initializes the browser session once at assembly startup, configures `ExtentReports` (`ExtentSparkReporter`), creates output folders, runs tests, and flushes the HTML report + closes the browser at assembly cleanup.
* **Page Object Models (`POM/`):** Encapsulate page navigation, element locators, explicit waits (`CommonMethods`), UI assertions, and cart API boundary checks (`BasePage`, `LoginPage`, `RegisterPage`, `HomePage`, `CartPage`).
* **Assistant & Data Helpers (`AssistantMethod/`, `Data/`, `Helpers/`):** Generate/read Excel test cases (`RegistrationAssistant`, `LoginAssistant`, `CatalogAssistant`, `CartAssistant`), query PostgreSQL for authoritative catalog/cart state (`DatabaseHelper`), run adversarial probes (`AdversarialAuditHelper`), and manage sessions (`TestSessionHelper`).
* **Test Suites (`TestMethods/`):** Execute functional scenarios (`SEL-01` to `SEL-06`) and cross-cutting security/parity audits (`SystemStressAuditTests`), logging steps and capturing failure screenshots.

---

## 2. What Needs to Be Changed on the Examiner's Machine

Before running the suite on another machine, review and adjust values to match the examiner's local setup:

* **Application & API URLs (`Data/GlobalConstants.cs`):** Update `BaseUrl`, `ApiBaseUrl`, `HomePageUrl`, `LoginUrl`, and `RegisterUrl` if the web app or API is not hosted at `http://localhost:4200/` (or its corresponding API port).
* **PostgreSQL Connection Settings (`Data/GlobalConstants.cs` / `Helpers/DatabaseHelper.cs`):** Update `Host`, `Port` (currently `5433`), `Database` (`ecommerce_db`), `Username` (`postgres`), and `Password` to match the local PostgreSQL container/instance.
* **Project Root & Output Paths (`Data/GlobalConstants.cs`):** Verify `ProjectRootPath` and report/screenshot folder names (`Reports`, `Screenshots`) so paths resolve cleanly on the examiner's directory layout.
* **Default Test Credentials & Timeouts (`Data/GlobalConstants.cs`):** Confirm default passwords, timeouts, or test counts if seed data or local machine speed differs.

---

## 3. Excel Files, Screenshots, and Reports

* **Excel Files (`TestData/`):**
  * `UsersData.xlsx`: Stores generated registration candidates (`RegisteredUsers`), verified login credentials (`LoginInfo`), and login scenarios (`LoginTestCases`). If removed or empty before a run, registration/login setup can regenerate it.
  * `CatalogTestData.xlsx`: Stores dynamically generated search keywords (`SearchKeywords`), category filter cases (`CategoryFilters`), cart scenarios (`CartScenarios`), quantity validation rows (`CartQuantities`), and exported audit bugs (`DiscoveredBugs`).
* **Screenshots (`Screenshots/`):** Saved as `.png` files via `CommonMethods.TakeScreenShot` when a test failure or audit defect is recorded, then linked to the corresponding failure entry in the HTML report.
* **HTML Report (`Reports/ExtentReport.html`):** Generated at the end of the test run by flushing `ExtentReports`. Opens directly in any web browser with no web server required, showing execution order, step logs, status counts, and failure screenshots.

---

## 4. Test Methods & Their Purpose

* **`RegistrationTests.SEL02_RegisterCustomersFromRegisteredUsersSheet` (`SEL-02`):** Generates unique customer accounts into `UsersData.xlsx`, registers them through the UI, verifies redirect to Home, and saves verified credentials to `LoginInfo`.
* **`LoginTests.SEL01_DataDrivenLoginFromLoginTestCasesSheet` (`SEL-01`):** Ensures usable credentials exist, refreshes/loads positive and negative cases from `LoginTestCases`, and verifies either Home redirection or validation/error feedback.
* **`ProductSearchTests.SEL03_DataDrivenProductSearchWithEdgeAndOverflowCases` (`SEL-03`):** Scrapes live product titles, builds positive, special-character/boundary, and negative/overflow search queries in `CatalogTestData.xlsx`, and checks rendered product cards and result counters.
* **`ProductCategoryTests.SEL04_VerifyProductCategoriesAndCompareAgainstDatabase` (`SEL-04`):** Compares UI category dropdown options/counts and paginated filtered results against active categories and products in PostgreSQL.
* **`AddToCartTests.SEL05_AddProductToCartAndVerifyCountsAndPrices` (`SEL-05`):** Executes single-item, discounted, multi-quantity, multi-product, and out-of-stock cart scenarios from `CartScenarios`, validating navbar badges, line totals, order totals, and `CartItems` rows in PostgreSQL.
* **`CartQuantityTests.SEL06_ValidateCartQuantitiesAndSubtotalsFromExcel` (`SEL-06`):** Validates `CartQuantities` (`QTY-xx`) subtotals/totals for valid quantities, minimum-quantity UI guardrails, and backend `PUT /api/cart/items/{id}` rejection of invalid/zero/negative/over-stock quantities.
* **`SystemStressAuditTests.Audit_SEL01_To_SEL06_ForLoggableDefects` (`AdversarialAudit`):** Probes `SEL-01` through `SEL-06` for XSS/SQLi/overflow payloads, broken product images, database-vs-UI count mismatches, out-of-stock/stock-cap bypasses, and API quantity tampering, exporting findings to `DiscoveredBugs`.

---

## 5. Prerequisites, Preconditions & Clean Execution Notes

* **Prerequisites:** .NET 9 SDK, a Chromium-based browser (Chrome/Edge) supported by your WebDriver setup, running EduShop web/API services, and a running PostgreSQL instance (`ecommerce_db`) seeded with categories, products, and stock values.
* **Preconditions:** Ensure no stale browser processes or locked `.xlsx` files are open in Excel before running tests, as open workbooks can block read/write updates.
* **Clean Execution:** Rebuild the solution in Visual Studio or via `dotnet build`, run the suite from Test Explorer or `dotnet test`, and inspect `Reports/ExtentReport.html` (plus `Screenshots/` and `TestData/*.xlsx`) after completion.
