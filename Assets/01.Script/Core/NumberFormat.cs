using UnityEngine;

namespace BeforeTheTide.Core
{
    public static class NumberFormat
    {
        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "0";
            bool neg = value < 0.0;
            double abs = neg ? -value : value;
            string prefix = neg ? "-" : "";

            if (abs >= 100000000.0)
            {
                return prefix + (abs / 100000000.0).ToString("0.##") + "억";
            }
            if (abs >= 10000.0)
            {
                double man = abs / 10000.0;
                return prefix + (man >= 100.0 ? man.ToString("0") : man.ToString("0.#")) + "만";
            }
            return prefix + System.Math.Floor(abs).ToString("N0");
        }

        public static string FormatRate(double valuePerSec)
        {
            if (valuePerSec <= 0.0001) return "0/초";
            if (valuePerSec >= 10000.0) return Format(valuePerSec) + "/초";
            if (valuePerSec >= 10.0) return valuePerSec.ToString("0.#") + "/초";
            return valuePerSec.ToString("0.0") + "/초";
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            int m = total / 60;
            int s = total % 60;
            return $"{m:00}:{s:00}";
        }

        public static string FormatPayback(double cost, double gainPerSec)
        {
            if (gainPerSec <= 0.0001) return "";
            double sec = cost / gainPerSec;
            if (sec >= 3600.0) return $"{sec / 3600.0:0.0}시간";
            if (sec >= 60.0) return $"{sec / 60.0:0.0}분";
            return $"{sec:0}초";
        }
    }
}
