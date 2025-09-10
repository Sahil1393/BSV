using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;

namespace ChemCurvesApp
{
    class Program
    {
        static void Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("=== Chemical Interaction Curves (Console) ===\n");

            while (true)
            {
                Console.WriteLine("Menu:");
                Console.WriteLine("  1) Fe–C Binary Phase Diagram");
                Console.WriteLine("  2) Exothermic Reactor Stability Map (Ignition–Extinction)");
                Console.WriteLine("  3) Van't Hoff Analysis (ΔH°, ΔS°)");
                Console.WriteLine("  4) Exit");
                Console.Write("\nSelect option (1-4): ");

                var key = Console.ReadLine()?.Trim();
                Console.WriteLine();

                switch (key)
                {
                    case "1":
                        RunFeCPhaseDiagram();
                        break;
                    case "2":
                        RunReactorStability();
                        break;
                    case "3":
                        RunVanHoffAnalysis();
                        break;
                    case "4":
                        return;
                    default:
                        Console.WriteLine("Invalid option.\n");
                        break;
                }
            }
        }

        static void RunFeCPhaseDiagram()
        {
            Console.WriteLine(">> Fe–C Binary Phase Diagram (approximate model)\n");

            double cMin = ReadDouble("Start composition (%C)", 0.0);
            double cMax = ReadDouble("End composition (%C)", 6.7);
            double cStep = ReadPositiveDouble("Step (%C)", 0.2);
            double baseTemp = ReadDouble("Base reference temperature (°C)", 700);
            double slope = ReadDouble("Liquidus-like slope (°C per %C)", 100);

            Console.WriteLine();
            Console.WriteLine("Composition (%C)\tTemp (°C)\tPhase");
            Console.WriteLine("-----------------------------------------------");

            var rows = new List<(double comp, double temp, string phase)>();

            for (double comp = cMin; comp <= cMax + 1e-9; comp += cStep)
            {
                double temp = baseTemp + comp * slope;
                string phase = FeCPhaseModel.GetPhase(comp, temp);
                rows.Add((Round(comp, 4), Round(temp, 2), phase));
                Console.WriteLine($"{comp,8:F2}\t\t{temp,8:F2}\t{phase}");
            }

            Console.WriteLine();
            if (AskYesNo("Export CSV? (y/n)", "n"))
            {
                string path = ReadString("File path", "FeC_PhaseDiagram.csv");
                CsvExporter.Write(path, new[] { "Composition_%C", "Temperature_C", "Phase" }, rows,
                    r => new[] { r.comp.ToString(CultureInfo.InvariantCulture), r.temp.ToString(CultureInfo.InvariantCulture), r.phase });
                Console.WriteLine($"Saved: {Path.GetFullPath(path)}\n");
            }
        }

        static class FeCPhaseModel
        {
            public static string GetPhase(double compPctC, double tempC)
            {
                double liquidus = 1493 - 80 * compPctC;
                double austeniteMin = 727 + 40 * Math.Max(0, compPctC - 0.8);
                double ferriteMaxC = 0.8;

                if (tempC >= liquidus) return "Liquid";
                if (tempC >= austeniteMin && tempC < liquidus)
                {
                    if (compPctC < 2.0) return "Austenite (γ)";
                    return "Austenite + Cementite";
                }
                if (compPctC <= ferriteMaxC && tempC < 750) return "Ferrite (α) / Pearlite";
                if (compPctC >= 2.0 && tempC < 1147) return "Cementite (Fe3C) / Ledeburite";
                return "Pearlite / Mixed";
            }
        }

        static void RunReactorStability()
        {
            Console.WriteLine(">> Exothermic Reactor Stability Map\n");
            int tMin = (int)ReadDouble("Start temperature (°C)", 200);
            int tMax = (int)ReadDouble("End temperature (°C)", 800);
            int tStep = (int)ReadPositiveDouble("Step (°C)", 25);
            double t50 = ReadDouble("T50 (°C) — temp at 50% conversion", 500);
            double k = ReadDouble("Steepness factor", 0.02);

            Console.WriteLine();
            Console.WriteLine("Temp (°C)\tConversion (%)\tRegion");
            Console.WriteLine("------------------------------------------");

            var rows = new List<(int T, double X, string R)>();

            for (int T = tMin; T <= tMax; T += tStep)
            {
                double X = 100.0 / (1 + Math.Exp(-k * (T - t50)));
                string region = StabilityRegion(X);
                rows.Add((T, Round(X, 2), region));
                Console.WriteLine($"{T,8}\t{X,13:F2}\t{region}");
            }

            Console.WriteLine();
            if (AskYesNo("Export CSV? (y/n)", "n"))
            {
                string path = ReadString("File path", "Reactor_Stability.csv");
                CsvExporter.Write(path, new[] { "Temperature_C", "Conversion_pct", "Region" }, rows,
                    r => new[] { r.T.ToString(CultureInfo.InvariantCulture), r.X.ToString(CultureInfo.InvariantCulture), r.R });
                Console.WriteLine($"Saved: {Path.GetFullPath(path)}\n");
            }
        }

        static string StabilityRegion(double conversionPct)
        {
            if (conversionPct < 30) return "Extinction";
            if (conversionPct > 70) return "Ignition";
            return "Transition";
        }

        static void RunVanHoffAnalysis()
        {
            Console.WriteLine(">> Van't Hoff Analysis (Thermodynamics Parameters)\n");

            // Data input - manual or from CSV
            var dataPoints = new List<(double Temperature, double EquilibriumConstant)>();

            // Option for data input
            Console.WriteLine("Choose input method:");
            Console.WriteLine("  1) Manual entry");
            Console.WriteLine("  2) CSV import");
            Console.Write("Select option (1-2): ");

            string inputMethod = Console.ReadLine()?.Trim();
            if (inputMethod == "2")
            {
                string path = ReadString("CSV file path", "data.csv");
                dataPoints = ImportCsvData(path);
            }
            else
            {
                dataPoints = ManualDataEntry();
            }

            if (dataPoints.Count < 2)
            {
                Console.WriteLine("Error: At least 2 data points required for analysis.\n");
                return;
            }

            // Perform calculations
            var results = CalculateVanHoffParameters(dataPoints);

            // Display results
            DisplayVanHoffResults(results);

            // Export option
            if (AskYesNo("Export results? (y/n)", "n"))
            {
                string path = ReadString("File path", "vanthoff_results.csv");
                ExportVanHoffResults(results, path);
                Console.WriteLine($"Saved: {Path.GetFullPath(path)}\n");
            }
        }

        static List<(double Temperature, double EquilibriumConstant)> ManualDataEntry()
        {
            var data = new List<(double, double)>();
            Console.WriteLine("\nEnter data points (temperature in K, equilibrium constant K):");
            Console.WriteLine("Enter blank for temperature to finish");

            int count = 1;
            while (true)
            {
                Console.WriteLine($"\nData point #{count}:");
                double temp = ReadDouble("Temperature (K)", double.NaN);
                if (double.IsNaN(temp)) break;

                double k = ReadPositiveDouble("Equilibrium Constant K", double.NaN);
                if (double.IsNaN(k)) break;

                data.Add((temp, k));
                count++;
            }

            return data;
        }

        static List<(double Temperature, double EquilibriumConstant)> ImportCsvData(string filePath)
        {
            var data = new List<(double, double)>();

            try
            {
                if (!File.Exists(filePath))
                {
                    Console.WriteLine($"File not found: {filePath}");
                    return data;
                }

                using var reader = new StreamReader(filePath);
                // Skip header
                string headerLine = reader.ReadLine();

                while (!reader.EndOfStream)
                {
                    var line = reader.ReadLine();
                    if (line == null) break;

                    var values = line.Split(',');

                    if (values.Length >= 2 &&
                        double.TryParse(values[0], NumberStyles.Any, CultureInfo.InvariantCulture, out double temp) &&
                        double.TryParse(values[1], NumberStyles.Any, CultureInfo.InvariantCulture, out double k))
                    {
                        data.Add((temp, k));
                    }
                }

                Console.WriteLine($"Successfully imported {data.Count} data points.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error importing CSV: {ex.Message}");
            }

            return data;
        }

        static VanHoffResults CalculateVanHoffParameters(List<(double T, double K)> dataPoints)
        {
            // Prepare arrays for regression
            var xValues = new double[dataPoints.Count];
            var yValues = new double[dataPoints.Count];

            for (int i = 0; i < dataPoints.Count; i++)
            {
                xValues[i] = 1.0 / dataPoints[i].T;      // 1/T
                yValues[i] = Math.Log(dataPoints[i].K);   // ln(K)
            }

            // Perform linear regression
            (double slope, double intercept, double rSquared) = LinearRegression(xValues, yValues);

            // Calculate thermodynamics parameters
            const double R = 8.314; // J/mol·K
            double deltaH = -slope * R;          // J/mol
            double deltaS = intercept * R;       // J/mol·K

            // Calculate predicted values and residuals
            var predictedLnK = new double[dataPoints.Count];
            var residuals = new double[dataPoints.Count];
            var percentErrors = new double[dataPoints.Count];

            for (int i = 0; i < dataPoints.Count; i++)
            {
                predictedLnK[i] = slope * xValues[i] + intercept;
                residuals[i] = yValues[i] - predictedLnK[i];
                percentErrors[i] = Math.Abs(residuals[i] / yValues[i]) * 100;
            }

            return new VanHoffResults
            {
                Slope = slope,
                Intercept = intercept,
                RSquared = rSquared,
                DeltaH = deltaH / 1000,          // Convert to kJ/mol
                DeltaS = deltaS,
                DataPoints = dataPoints,
                XVals = xValues,
                YVals = yValues,
                PredictedYVals = predictedLnK,
                Residuals = residuals,
                PercentErrors = percentErrors
            };
        }

        static (double slope, double intercept, double rSquared) LinearRegression(double[] xVals, double[] yVals)
        {
            if (xVals.Length != yVals.Length)
                throw new ArgumentException("Input arrays must have the same length");

            int n = xVals.Length;
            double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0, sumY2 = 0;

            for (int i = 0; i < n; i++)
            {
                sumX += xVals[i];
                sumY += yVals[i];
                sumXY += xVals[i] * yVals[i];
                sumX2 += xVals[i] * xVals[i];
                sumY2 += yVals[i] * yVals[i];
            }

            double slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);
            double intercept = (sumY - slope * sumX) / n;

            // Calculate R-squared
            double ssTotal = sumY2 - (sumY * sumY) / n;
            double ssResidual = 0;
            for (int i = 0; i < n; i++)
            {
                double predicted = slope * xVals[i] + intercept;
                ssResidual += (yVals[i] - predicted) * (yVals[i] - predicted);
            }

            double rSquared = 1.0 - (ssResidual / ssTotal);

            return (slope, intercept, rSquared);
        }

        static void DisplayVanHoffResults(VanHoffResults results)
        {
            Console.WriteLine("\nVan't Hoff Analysis Results");
            Console.WriteLine("============================");

            // Display regression equation
            Console.WriteLine($"Regression Equation: ln(K) = {results.Slope:F4}*(1/T) + {results.Intercept:F4}");
            Console.WriteLine($"R² = {results.RSquared:F6}");

            // Display thermodynamics parameters
            Console.WriteLine($"\nThermodynamics Parameters:");
            Console.WriteLine($"ΔH° = {results.DeltaH:F2} kJ/mol");
            Console.WriteLine($"ΔS° = {results.DeltaS:F2} J/mol·K");

            // Calculate and display ΔG° at 298K
            double deltaG298 = results.DeltaH * 1000 - 298.15 * results.DeltaS;
            Console.WriteLine($"ΔG°(298K) = {deltaG298 / 1000:F2} kJ/mol");

            // Interpretation
            Console.WriteLine($"\nInterpretation:");
            Console.WriteLine(results.DeltaH > 0 ?
                "ΔH° > 0: Endothermic reaction (requires heat)" :
                "ΔH° < 0: Exothermic reaction (releases heat)");

            Console.WriteLine(results.DeltaS > 0 ?
                "ΔS° > 0: Increase in disorder" :
                "ΔS° < 0: Decrease in disorder");

            // Display data table
            Console.WriteLine($"\nData Analysis:");
            Console.WriteLine("T (K)\t\t1/T (K⁻¹)\tK\t\tln(K)\t\tPredicted ln(K)\tResidual\t% Error");
            Console.WriteLine("-------------------------------------------------------------------------------------------");

            for (int i = 0; i < results.DataPoints.Count; i++)
            {
                Console.WriteLine($"{results.DataPoints[i].T:F2}\t{results.XVals[i]:E4}\t{results.DataPoints[i].K:E4}\t{results.YVals[i]:F4}\t{results.PredictedYVals[i]:F4}\t{results.Residuals[i]:E4}\t{results.PercentErrors[i]:F2}%");
            }
        }

        static void ExportVanHoffResults(VanHoffResults results, string filePath)
        {
            try
            {
                using var writer = new StreamWriter(filePath, false, new UTF8Encoding(true));

                // Write header with parameters
                writer.WriteLine("Van't Hoff Analysis Results");
                writer.WriteLine($"Regression Equation,ln(K) = {results.Slope:F4}*(1/T) + {results.Intercept:F4}");
                writer.WriteLine($"R Squared,{results.RSquared:F6}");
                writer.WriteLine($"Delta H (kJ/mol),{results.DeltaH:F2}");
                writer.WriteLine($"Delta S (J/mol·K),{results.DeltaS:F2}");
                writer.WriteLine(",,,");

                // Write data table header
                writer.WriteLine("Temperature (K),1/T (K⁻¹),Equilibrium Constant (K),ln(K),Predicted ln(K),Residual,% Error");

                // Write data points
                for (int i = 0; i < results.DataPoints.Count; i++)
                {
                    writer.WriteLine($"{results.DataPoints[i].T.ToString(CultureInfo.InvariantCulture)}," +
                                   $"{(1.0 / results.DataPoints[i].T).ToString(CultureInfo.InvariantCulture)}," +
                                   $"{results.DataPoints[i].K.ToString(CultureInfo.InvariantCulture)}," +
                                   $"{results.YVals[i].ToString(CultureInfo.InvariantCulture)}," +
                                   $"{results.PredictedYVals[i].ToString(CultureInfo.InvariantCulture)}," +
                                   $"{results.Residuals[i].ToString(CultureInfo.InvariantCulture)}," +
                                   $"{results.PercentErrors[i].ToString(CultureInfo.InvariantCulture)}");
                }

                Console.WriteLine("Results exported successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error exporting results: {ex.Message}");
            }
        }

        static double ReadDouble(string label, double def)
        {
            Console.Write($"{label} [default {def}]: ");
            var s = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(s)) return def;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return v;
            Console.WriteLine("Invalid number, using default.");
            return def;
        }

        static double ReadPositiveDouble(string label, double def)
        {
            while (true)
            {
                double v = ReadDouble(label, def);
                if (v > 0) return v;
                Console.WriteLine("Enter a positive value.");
            }
        }

        static string ReadString(string label, string def)
        {
            Console.Write($"{label} [default {def}]: ");
            var s = Console.ReadLine();
            return string.IsNullOrWhiteSpace(s) ? def : s.Trim();
        }

        static bool AskYesNo(string label, string def = "n")
        {
            Console.Write($"{label} ");
            var s = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(s)) s = def.ToLowerInvariant();
            return s == "y" || s == "yes";
        }

        static double Round(double v, int decimals) => Math.Round(v, decimals, MidpointRounding.AwayFromZero);
    }

    class VanHoffResults
    {
        public double Slope { get; set; }
        public double Intercept { get; set; }
        public double RSquared { get; set; }
        public double DeltaH { get; set; } // kJ/mol
        public double DeltaS { get; set; } // J/mol·K
        public List<(double T, double K)> DataPoints { get; set; } = new List<(double T, double K)>();
        public double[] XVals { get; set; } = Array.Empty<double>(); // 1/T values
        public double[] YVals { get; set; } = Array.Empty<double>(); // ln(K) values
        public double[] PredictedYVals { get; set; } = Array.Empty<double>();
        public double[] Residuals { get; set; } = Array.Empty<double>();
        public double[] PercentErrors { get; set; } = Array.Empty<double>();
    }

    static class CsvExporter
    {
        public static void Write<T>(string filePath, string[] headers, IEnumerable<T> rows, Func<T, string[]> map)
        {
            using var sw = new StreamWriter(filePath, false, new UTF8Encoding(true));
            sw.WriteLine(string.Join(",", headers));
            foreach (var row in rows)
            {
                var cols = map(row);
                for (int i = 0; i < cols.Length; i++)
                {
                    cols[i] = CsvSafe(cols[i]);
                }
                sw.WriteLine(string.Join(",", cols));
            }
        }

        static string CsvSafe(string s)
        {
            if (s == null) return "";
            bool needQuotes = s.Contains(",") || s.Contains("\"") || s.Contains("\n");
            if (needQuotes)
            {
                s = "\"" + s.Replace("\"", "\"\"") + "\"";
            }
            return s;
        }
    }
}