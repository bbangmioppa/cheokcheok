using System;
using System.Globalization;

namespace CheokCheok
{
    // Read decimal literals and arithmetic operators only.
    internal sealed class Arithmetic
    {
        readonly string text;
        int index;

        Arithmetic(string text) { this.text = text; }

        internal static string Result(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 256) return null;
            var parser = new Arithmetic(text);
            try
            {
                decimal value = parser.Sum();
                parser.SkipSpaces();
                return parser.index == text.Length ? value.ToString("0.############################", CultureInfo.InvariantCulture) : null;
            }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
            catch (DivideByZeroException) { return null; }
        }

        decimal Sum()
        {
            decimal value = Product();
            while (true)
            {
                if (Take('+')) value += Product();
                else if (Take('-') || Take('−')) value -= Product();
                else return value;
            }
        }

        decimal Product()
        {
            decimal value = Factor();
            while (true)
            {
                if (Take('*') || Take('×')) value *= Factor();
                else if (Take('/') || Take('÷')) value /= Factor();
                else return value;
            }
        }

        decimal Factor()
        {
            if (Take('+')) return Factor();
            if (Take('-') || Take('−')) return -Factor();
            if (Take('('))
            {
                decimal value = Sum();
                if (!Take(')')) throw new FormatException();
                return value;
            }

            int start = index;
            while (index < text.Length && (text[index] == '.' || (text[index] >= '0' && text[index] <= '9'))) index++;
            decimal number;
            if (!decimal.TryParse(text.Substring(start, index - start), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out number)) throw new FormatException();
            return number;
        }

        bool Take(char token)
        {
            SkipSpaces();
            if (index == text.Length || text[index] != token) return false;
            index++;
            return true;
        }

        void SkipSpaces()
        {
            while (index < text.Length && (text[index] == ' ' || text[index] == '\t' || text[index] == '\u00a0')) index++;
        }
    }
}
