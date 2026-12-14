using System;
using System.Globalization;
using Newtonsoft.Json;

namespace GameEngine.Core.Math
{
    /// <summary>
    /// Arbitrary-magnitude floating-point number (Mantissa * 10^Exponent) designed for
    /// incremental/palace simulation games scaling into trillions, quadrillions, and beyond 1e308.
    /// </summary>
    [JsonConverter(typeof(BigNumberJsonConverter))]
    public struct BigNumber : IComparable<BigNumber>, IEquatable<BigNumber>
    {
        private const int PrecisionWindow = 16;

        private static readonly string[] Suffixes =
        {
            "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc"
        };

        public static readonly BigNumber Zero = new BigNumber(0.0, 0L);
        public static readonly BigNumber One = new BigNumber(1.0, 0L);

        public double Mantissa { get; private set; }
        public long Exponent { get; private set; }

        public bool IsZero => Mantissa == 0.0;
        public bool IsNegative => Mantissa < 0.0;
        public bool IsPositive => Mantissa > 0.0;

        public BigNumber(double mantissa, long exponent)
        {
            if (double.IsNaN(mantissa) || double.IsInfinity(mantissa))
            {
                throw new ArgumentException("Mantissa must be a finite number.", nameof(mantissa));
            }

            if (mantissa == 0.0)
            {
                Mantissa = 0.0;
                Exponent = 0L;
                return;
            }

            double sign = mantissa < 0.0 ? -1.0 : 1.0;
            double abs = System.Math.Abs(mantissa);
            long exp = exponent;

            if (abs >= 10.0 || abs < 1.0)
            {
                long shift = (long)System.Math.Floor(System.Math.Log10(abs));
                abs /= System.Math.Pow(10.0, shift);
                exp += shift;

                // Correct floating-point boundary rounding (e.g., 9.999999999999999 rounding to 10.0)
                if (abs >= 10.0)
                {
                    abs /= 10.0;
                    exp += 1;
                }
                else if (abs < 1.0)
                {
                    abs *= 10.0;
                    exp -= 1;
                }
            }

            Mantissa = sign * abs;
            Exponent = exp;
        }

        public BigNumber(double value) : this(value, 0L)
        {
        }

        public static BigNumber FromDouble(double value) => new BigNumber(value, 0L);
        public static BigNumber FromLong(long value) => new BigNumber((double)value, 0L);

        public static implicit operator BigNumber(double value) => new BigNumber(value, 0L);
        public static implicit operator BigNumber(long value) => new BigNumber((double)value, 0L);
        public static implicit operator BigNumber(int value) => new BigNumber((double)value, 0L);

        public double ToDouble()
        {
            if (IsZero) return 0.0;
            if (Exponent > 308) return IsNegative ? double.NegativeInfinity : double.PositiveInfinity;
            if (Exponent < -324) return 0.0;
            return Mantissa * System.Math.Pow(10.0, Exponent);
        }

        public static BigNumber Abs(BigNumber value)
        {
            return value.IsNegative ? new BigNumber(-value.Mantissa, value.Exponent) : value;
        }

        public static BigNumber Max(BigNumber a, BigNumber b) => a >= b ? a : b;
        public static BigNumber Min(BigNumber a, BigNumber b) => a <= b ? a : b;

        public static BigNumber Floor(BigNumber value)
        {
            if (value.IsZero) return Zero;
            if (value.Exponent >= 15) return value;
            if (value.Exponent < 0) return value.IsNegative ? new BigNumber(-1.0, 0L) : Zero;
            return new BigNumber(System.Math.Floor(value.ToDouble()), 0L);
        }

        public static BigNumber Ceiling(BigNumber value)
        {
            if (value.IsZero) return Zero;
            if (value.Exponent >= 15) return value;
            if (value.Exponent < 0) return value.IsPositive ? One : Zero;
            return new BigNumber(System.Math.Ceiling(value.ToDouble()), 0L);
        }

        public static BigNumber Round(BigNumber value)
        {
            if (value.IsZero) return Zero;
            if (value.Exponent >= 15) return value;
            if (value.Exponent < -1) return Zero;
            return new BigNumber(System.Math.Round(value.ToDouble()), 0L);
        }

        public static BigNumber Pow(BigNumber value, double power)
        {
            if (power == 0.0) return One;
            if (value.IsZero)
            {
                if (power < 0.0) throw new DivideByZeroException("Cannot raise zero to a negative power.");
                return Zero;
            }
            if (value.IsNegative)
            {
                throw new ArgumentException("Pow with non-integer power is not supported for negative BigNumbers.", nameof(value));
            }

            double log10Val = System.Math.Log10(value.Mantissa) + value.Exponent;
            double newLog10 = log10Val * power;
            long newExp = (long)System.Math.Floor(newLog10);
            double frac = newLog10 - newExp;
            double newMantissa = System.Math.Pow(10.0, frac);
            return new BigNumber(newMantissa, newExp);
        }

        public static BigNumber operator -(BigNumber value)
        {
            return value.IsZero ? Zero : new BigNumber(-value.Mantissa, value.Exponent);
        }

        public static BigNumber operator +(BigNumber a, BigNumber b)
        {
            if (a.IsZero) return b;
            if (b.IsZero) return a;

            if (a.Exponent < b.Exponent)
            {
                BigNumber temp = a;
                a = b;
                b = temp;
            }

            long diff = a.Exponent - b.Exponent;
            if (diff > PrecisionWindow)
            {
                return a;
            }

            double scaledB = b.Mantissa * System.Math.Pow(10.0, -diff);
            double sum = a.Mantissa + scaledB;
            if (System.Math.Abs(sum) < 1e-15)
            {
                return Zero;
            }

            return new BigNumber(sum, a.Exponent);
        }

        public static BigNumber operator -(BigNumber a, BigNumber b)
        {
            return a + (-b);
        }

        public static BigNumber operator *(BigNumber a, BigNumber b)
        {
            if (a.IsZero || b.IsZero) return Zero;
            return new BigNumber(a.Mantissa * b.Mantissa, a.Exponent + b.Exponent);
        }

        public static BigNumber operator /(BigNumber a, BigNumber b)
        {
            if (b.IsZero) throw new DivideByZeroException("Cannot divide BigNumber by zero.");
            if (a.IsZero) return Zero;
            return new BigNumber(a.Mantissa / b.Mantissa, a.Exponent - b.Exponent);
        }

        public int CompareTo(BigNumber other)
        {
            if (IsZero && other.IsZero) return 0;
            if (IsZero) return other.IsPositive ? -1 : 1;
            if (other.IsZero) return IsPositive ? 1 : -1;

            if (IsPositive && other.IsNegative) return 1;
            if (IsNegative && other.IsPositive) return -1;

            int sign = IsPositive ? 1 : -1;
            if (Exponent != other.Exponent)
            {
                return Exponent > other.Exponent ? sign : -sign;
            }

            double diff = Mantissa - other.Mantissa;
            if (System.Math.Abs(diff) < 1e-12) return 0;
            return diff > 0 ? 1 : -1;
        }

        public bool Equals(BigNumber other)
        {
            return CompareTo(other) == 0;
        }

        public override bool Equals(object obj)
        {
            return obj is BigNumber other && Equals(other);
        }

        public override int GetHashCode()
        {
            if (IsZero) return 0;
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + System.Math.Round(Mantissa, 10).GetHashCode();
                hash = hash * 31 + Exponent.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(BigNumber a, BigNumber b) => a.Equals(b);
        public static bool operator !=(BigNumber a, BigNumber b) => !a.Equals(b);
        public static bool operator <(BigNumber a, BigNumber b) => a.CompareTo(b) < 0;
        public static bool operator <=(BigNumber a, BigNumber b) => a.CompareTo(b) <= 0;
        public static bool operator >(BigNumber a, BigNumber b) => a.CompareTo(b) > 0;
        public static bool operator >=(BigNumber a, BigNumber b) => a.CompareTo(b) >= 0;

        public static BigNumber Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new FormatException("Cannot parse empty string as BigNumber.");
            }

            string trimmed = text.Trim();
            int eIdx = trimmed.IndexOf('e');
            if (eIdx < 0) eIdx = trimmed.IndexOf('E');

            if (eIdx >= 0)
            {
                string mantissaPart = trimmed.Substring(0, eIdx);
                string expPart = trimmed.Substring(eIdx + 1);
                double mantissa = double.Parse(mantissaPart, NumberStyles.Float, CultureInfo.InvariantCulture);
                long exp = long.Parse(expPart, NumberStyles.Integer, CultureInfo.InvariantCulture);
                return new BigNumber(mantissa, exp);
            }

            double val = double.Parse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture);
            return new BigNumber(val, 0L);
        }

        public string ToExactString()
        {
            if (IsZero) return "0";
            return Mantissa.ToString("R", CultureInfo.InvariantCulture) + "e" + Exponent.ToString(CultureInfo.InvariantCulture);
        }

        public string ToFormattedString(int decimals = 2)
        {
            if (IsZero) return "0";

            if (Exponent < 3 && Exponent >= -2)
            {
                double v = ToDouble();
                if (System.Math.Abs(v - System.Math.Round(v)) < 1e-6)
                {
                    return System.Math.Round(v).ToString("N0", CultureInfo.InvariantCulture);
                }
                return v.ToString("F" + decimals, CultureInfo.InvariantCulture);
            }

            if (Exponent >= 3)
            {
                long tier = Exponent / 3;
                if (tier < Suffixes.Length)
                {
                    long remainder = Exponent % 3;
                    double scaled = Mantissa * System.Math.Pow(10.0, remainder);
                    return scaled.ToString("F" + decimals, CultureInfo.InvariantCulture) + Suffixes[tier];
                }
            }

            return Mantissa.ToString("F" + decimals, CultureInfo.InvariantCulture) + "e" + Exponent.ToString(CultureInfo.InvariantCulture);
        }

        public override string ToString() => ToFormattedString();
    }

    public sealed class BigNumberJsonConverter : JsonConverter<BigNumber>
    {
        public override void WriteJson(JsonWriter writer, BigNumber value, JsonSerializer serializer)
        {
            writer.WriteValue(value.ToExactString());
        }

        public override BigNumber ReadJson(JsonReader reader, Type objectType, BigNumber existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
            {
                return BigNumber.Zero;
            }

            if (reader.TokenType == JsonToken.Integer || reader.TokenType == JsonToken.Float)
            {
                double val = Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture);
                return new BigNumber(val);
            }

            if (reader.TokenType == JsonToken.String)
            {
                string str = (string)reader.Value;
                return BigNumber.Parse(str);
            }

            if (reader.TokenType == JsonToken.StartObject)
            {
                double mantissa = 0.0;
                long exponent = 0L;
                while (reader.Read() && reader.TokenType != JsonToken.EndObject)
                {
                    if (reader.TokenType == JsonToken.PropertyName)
                    {
                        string prop = ((string)reader.Value).ToLowerInvariant();
                        reader.Read();
                        if (prop == "mantissa" || prop == "m")
                        {
                            mantissa = Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture);
                        }
                        else if (prop == "exponent" || prop == "e")
                        {
                            exponent = Convert.ToInt64(reader.Value, CultureInfo.InvariantCulture);
                        }
                    }
                }
                return new BigNumber(mantissa, exponent);
            }

            throw new JsonSerializationException("Unexpected token type when deserializing BigNumber: " + reader.TokenType);
        }
    }
}
