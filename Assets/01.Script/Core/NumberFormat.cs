namespace BeforeTheTide.Core
{
    public static class NumberFormat
    {
        private static readonly double[] Units = { 1e16, 1e12, 1e8, 1e4 };
        private static readonly string[] Names = { "경", "조", "억", "만" };

        /// <summary>Korean units with three leading digits: 9,999 / 1.23만 / 45.6억 / 789조.</summary>
        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) return "0";
            for (int i = 0; i < Units.Length; i++)
            {
                if (value < Units[i]) continue;
                double v = value / Units[i];
                return (v >= 1000.0 ? v.ToString("N0") : v >= 100.0 ? v.ToString("0") : v >= 10.0 ? v.ToString("0.#") : v.ToString("0.##")) + Names[i];
            }
            return System.Math.Floor(value).ToString("N0");
        }

        /// <summary>Same, but keeps a decimal while numbers are tiny.</summary>
        public static string FormatSmall(double value)
            => value < 100.0 ? value.ToString("0.#") : Format(value);

        public static string FormatMult(double value)
            => "x" + (value < 10.0 ? value.ToString("0.##") : value < 100.0 ? value.ToString("0.#") : Format(value));
    }
}
