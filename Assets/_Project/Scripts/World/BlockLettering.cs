using UnityEngine;

namespace Joak.World
{
    /// <summary>Üniforma ve araç yazıları için dokusuz 5x7 blok harfler.</summary>
    public static class BlockLettering
    {
        private static string[] Glyph(char c)
        {
            switch (c)
            {
                case 'A': return new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" };
                case 'C': return new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" };
                case 'D': return new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" };
                case 'I': return new[] { "11111", "00100", "00100", "00100", "00100", "00100", "11111" };
                case 'J': return new[] { "00111", "00010", "00010", "00010", "00010", "10010", "01100" };
                case 'L': return new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" };
                case 'M': return new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" };
                case 'N': return new[] { "10001", "11001", "10101", "10101", "10011", "10001", "10001" };
                case 'R': return new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" };
                case '1': return new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" };
                case '2': return new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" };
                case '5': return new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" };
                case '6': return new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" };
                case '0': return new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" };
                case '3': return new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" };
                case '4': return new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" };
                case '7': return new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" };
                case '8': return new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" };
                case '9': return new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" };
                case 'B': return new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" };
                case 'E': return new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" };
                case 'G': return new[] { "01111", "10000", "10000", "10111", "10001", "10001", "01111" };
                case 'H': return new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" };
                case 'İ': return new[] { "00100", "00000", "11111", "00100", "00100", "00100", "11111" };
                case 'K': return new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" };
                case 'O': return new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" };
                case 'P': return new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" };
                case 'S': return new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" };
                case 'T': return new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" };
                case 'U': return new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" };
                case 'V': return new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" };
                case 'Y': return new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" };
                case 'Z': return new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" };
                default: return null;
            }
        }

        /// <summary>
        /// Yazı yerel +X boyunca dizilir ve yerel -Z'ye bakar; rotation ile yönlendirilir.
        /// </summary>
        public static void Add(ProceduralMeshBuilder builder, Material material, string text, Vector3 center,
            Quaternion rotation, float width)
        {
            if (string.IsNullOrEmpty(text)) return;

            float pixel = width / (text.Length * 6 - 1);
            float left = -width * 0.5f;
            Vector3 normal = rotation * Vector3.back;

            for (int letter = 0; letter < text.Length; letter++)
            {
                string[] rows = Glyph(text[letter]);
                if (rows == null) continue;

                for (int row = 0; row < 7; row++)
                for (int column = 0; column < 5; column++)
                {
                    if (rows[row][column] != '1') continue;
                    float x = left + (letter * 6 + column) * pixel;
                    float y = (3.5f - row) * pixel;
                    builder.Quad(material,
                        center + rotation * new Vector3(x, y - pixel, 0f),
                        center + rotation * new Vector3(x, y, 0f),
                        center + rotation * new Vector3(x + pixel, y, 0f),
                        center + rotation * new Vector3(x + pixel, y - pixel, 0f),
                        normal);
                }
            }
        }
    }
}
