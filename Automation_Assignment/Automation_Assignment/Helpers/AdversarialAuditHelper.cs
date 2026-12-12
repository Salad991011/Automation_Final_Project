using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenQA.Selenium;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Represents a single reproducible software defect uncovered during automated adversarial
    /// or boundary stress testing, formatted for export to the DiscoveredBugs Excel worksheet.
    /// </summary>
    public class DiscoveredDefectRecord
    {
        public string BugId { get; set; } = string.Empty;
        public string Module { get; set; } = string.Empty;
        public string VectorId { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string PayloadPreview { get; set; } = string.Empty;
        public string ExpectedBehavior { get; set; } = string.Empty;
        public string ActualSymptom { get; set; } = string.Empty;
        public string DetectedAtUtc { get; set; } = string.Empty;
    }

    /// <summary>
    /// Executes reusable adversarial, encoding, and overflow payload sweeps across any UI module,
    /// capturing browser alerts, reflected/stored XSS, server crashes, and domain-specific defects
    /// without aborting mid-run.
    /// </summary>
    public static class AdversarialAuditHelper
    {
        private static readonly string[] BugHeaders =
        {
            "Bug_ID",
            "Module",
            "Vector_ID",
            "Category",
            "PayloadPreview",
            "ExpectedBehavior",
            "ActualSymptom",
            "DetectedAtUtc"
        };

        /// <summary>
        /// Runs every vector in <paramref name="vectors"/> against <paramref name="executeAction"/>,
        /// checks for universal browser/security failures plus <paramref name="evaluateDomainDefect"/>,
        /// and collects all discovered defects into a list.
        /// </summary>
        public static List<DiscoveredDefectRecord> RunVectorAudit(
            IWebDriver driver,
            string moduleTag,
            IEnumerable<GlobalConstants.AdversarialVector> vectors,
            Action<GlobalConstants.AdversarialVector> executeAction,
            Func<GlobalConstants.AdversarialVector, string?> evaluateDomainDefect)
        {
            var defects = new List<DiscoveredDefectRecord>();

            foreach (GlobalConstants.AdversarialVector vector in vectors)
            {
                string? symptom = null;

                try
                {
                    executeAction(vector);

                    if (TryDismissUnexpectedAlert(driver, out string alertText))
                    {
                        symptom = $"CRITICAL XSS/Dialog: Unexpected browser alert triggered ('{alertText}').";
                    }
                    else if (DidXssFlagExecute(driver))
                    {
                        symptom = "CRITICAL Stored/Reflected XSS: Injected script executed in browser DOM.";
                    }
                    else if (IsServerOrFatalErrorPage(driver))
                    {
                        symptom = $"Server/Crash Page rendered at URL '{driver.Url}'.";
                    }
                    else
                    {
                        symptom = evaluateDomainDefect(vector);
                    }
                }
                catch (Exception ex)
                {
                    symptom = $"Unhandled exception during execution: {ex.GetType().Name} - {ex.Message}";
                }

                if (!string.IsNullOrWhiteSpace(symptom))
                {
                    defects.Add(new DiscoveredDefectRecord
                    {
                        BugId = $"{GlobalConstants.BugIdPrefix}{defects.Count + 1:D2}",
                        Module = moduleTag,
                        VectorId = vector.VectorId,
                        Category = vector.Category,
                        PayloadPreview = vector.Payload.Length > 60
                            ? $"{vector.Payload[..60]}... (len={vector.Payload.Length})"
                            : vector.Payload,
                        ExpectedBehavior = vector.ExpectedSafeBehavior,
                        ActualSymptom = symptom,
                        DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                    });
                }
            }

            return defects;
        }

        /// <summary>
        /// Exports all discovered defects to the <c>DiscoveredBugs</c> sheet in <c>CatalogTestData.xlsx</c>
        /// and fails the audit test with a structured summary if one or more defects were caught.
        /// </summary>
        public static void ExportAndAssertZeroDefects(
            IReadOnlyList<DiscoveredDefectRecord> defects,
            string suiteSummaryTag)
        {
            if (defects.Count == 0)
            {
                return;
            }

            ExcelWorkbookHelper.WriteRowsToSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.DiscoveredBugsSheetName,
                BugHeaders,
                defects,
                (sheet, row, bug) =>
                {
                    sheet.Cell(row, 1).Value = bug.BugId;
                    sheet.Cell(row, 2).Value = bug.Module;
                    sheet.Cell(row, 3).Value = bug.VectorId;
                    sheet.Cell(row, 4).Value = bug.Category;
                    sheet.Cell(row, 5).Value = bug.PayloadPreview;
                    sheet.Cell(row, 6).Value = bug.ExpectedBehavior;
                    sheet.Cell(row, 7).Value = bug.ActualSymptom;
                    sheet.Cell(row, 8).Value = bug.DetectedAtUtc;
                });

            string summary = string.Join(
                Environment.NewLine,
                defects.Select(d => $"  - [{d.BugId} | {d.Module} | {d.VectorId} ({d.Category})]: {d.ActualSymptom}"));

            Assert.Fail(
                $"{suiteSummaryTag} uncovered {defects.Count} loggable defect(s) (exported to CatalogTestData.xlsx -> {GlobalConstants.DiscoveredBugsSheetName}):{Environment.NewLine}{summary}");
        }

        private static bool TryDismissUnexpectedAlert(IWebDriver driver, out string alertText)
        {
            try
            {
                IAlert alert = driver.SwitchTo().Alert();
                alertText = alert.Text ?? "(empty alert)";
                alert.Accept();
                return true;
            }
            catch (NoAlertPresentException)
            {
                alertText = string.Empty;
                return false;
            }
        }

        private static bool DidXssFlagExecute(IWebDriver driver)
        {
            try
            {
                object? flag = ((IJavaScriptExecutor)driver).ExecuteScript("return window.__xssFired === true;");
                return flag is bool b && b;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsServerOrFatalErrorPage(IWebDriver driver)
        {
            try
            {
                string title = driver.Title ?? string.Empty;
                return title.Contains("500", StringComparison.OrdinalIgnoreCase)
                    || title.Contains("Internal Server Error", StringComparison.OrdinalIgnoreCase)
                    || title.Contains("Whitelabel Error", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}