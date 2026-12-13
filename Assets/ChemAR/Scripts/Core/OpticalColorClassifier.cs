using UnityEngine;

namespace ChemAR.Core
{
    /// <summary>
    /// Normalized-RGB optical color classifier used by tracked cards to verify card color families
    /// (including H, O, Na, Cl, C, N, S, Fe, Ca, Mg) under varying indoor lighting.
    /// </summary>
    public static class OpticalColorClassifier
    {
        public struct ColorVoteHistogram
        {
            public int redVotes;
            public int orangeVotes;
            public int yellowVotes;
            public int greenVotes;
            public int tealVotes;
            public int cyanVotes;
            public int deepBlueVotes;
            public int purpleVotes;
            public int magentaVotes;
            public int neutralDarkVotes;

            public int VividTotal => redVotes + orangeVotes + yellowVotes + greenVotes + tealVotes +
                                     cyanVotes + deepBlueVotes + purpleVotes + magentaVotes;
        }

        public static void TallyColorSample(Color c, ref ColorVoteHistogram votes, out bool counted)
        {
            counted = false;
            float r = c.r, g = c.g, b = c.b;
            float maxVal = Mathf.Max(r, Mathf.Max(g, b));
            float minVal = Mathf.Min(r, Mathf.Min(g, b));
            float sat = (maxVal > 0.001f) ? (maxVal - minVal) / maxVal : 0f;

            // Skip bright white paper / glare and pure black ink
            if (r > 0.88f && g > 0.88f && b > 0.88f) return;
            if (maxVal < 0.06f) return;

            counted = true;

            if (maxVal < 0.45f && sat < 0.24f)
            {
                votes.neutralDarkVotes++;
            }

            if (sat < 0.20f) return;

            float sum = r + g + b + 0.001f;
            float nr = r / sum;
            float ng = g / sum;
            float nb = b / sum;

            if (nr > 0.36f && ng > 0.33f && nb < 0.20f)
            {
                votes.yellowVotes++;
            }
            else if (nr > 0.44f && ng >= 0.19f && ng <= 0.33f && nb < 0.18f)
            {
                votes.orangeVotes++;
            }
            else if (nr > 0.44f && ng < 0.19f && nr > ng * 1.50f && nr > nb * 1.25f)
            {
                votes.redVotes++;
            }
            else if (nr > 0.36f && nb > 0.22f && ng < 0.22f && nr >= nb * 1.15f)
            {
                votes.magentaVotes++;
            }
            else if (ng > 0.42f && nr < 0.25f && ng > nb * 1.45f)
            {
                votes.greenVotes++;
            }
            else if (ng > 0.32f && nb > 0.28f && nr < 0.26f && ng >= nb * 0.90f && ng <= nb * 1.45f)
            {
                votes.tealVotes++;
            }
            else if (nb > 0.33f && nr > 0.22f && ng < 0.26f && nb >= nr * 1.05f)
            {
                votes.purpleVotes++;
            }
            else if (nb > 0.34f && ng > 0.26f && nr < 0.24f && nb <= ng * 1.65f)
            {
                votes.cyanVotes++;
            }
            else if (nb > 0.42f && nr < 0.26f && nb > ng * 1.65f)
            {
                votes.deepBlueVotes++;
            }
        }

        public static void EvaluateElementColor(
            string symbol,
            in ColorVoteHistogram v,
            bool isDisputed,
            out bool exactMatch,
            out bool fallbackVerified,
            out bool contradiction)
        {
            exactMatch = false;
            fallbackVerified = false;
            contradiction = false;

            switch (symbol)
            {
                case "O":
                    exactMatch = v.redVotes > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.deepBlueVotes == 0 && v.cyanVotes == 0;
                    if (!exactMatch && v.orangeVotes > 0 && v.redVotes == 0 && v.yellowVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.greenVotes + v.tealVotes + v.deepBlueVotes + v.cyanVotes + v.purpleVotes + v.yellowVotes) >= 2 && (v.redVotes + v.orangeVotes) == 0;
                    break;

                case "Fe":
                    exactMatch = v.orangeVotes > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.deepBlueVotes == 0 && v.cyanVotes == 0 && v.yellowVotes == 0;
                    if (!exactMatch && v.redVotes > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.deepBlueVotes == 0 && v.cyanVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.greenVotes + v.tealVotes + v.deepBlueVotes + v.cyanVotes + v.purpleVotes + v.magentaVotes) >= 2 && (v.orangeVotes + v.redVotes) == 0;
                    break;

                case "S":
                    exactMatch = v.yellowVotes > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.deepBlueVotes == 0 && v.purpleVotes == 0 && v.magentaVotes == 0;
                    if (!exactMatch && v.orangeVotes > 0 && v.redVotes == 0 && v.greenVotes == 0 && v.deepBlueVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.deepBlueVotes + v.cyanVotes + v.purpleVotes + v.magentaVotes + v.tealVotes) >= 2 && (v.yellowVotes + v.orangeVotes) == 0;
                    break;

                case "Ca":
                    exactMatch = v.magentaVotes > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.yellowVotes == 0;
                    if (!exactMatch && (v.redVotes + v.purpleVotes) > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.yellowVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.greenVotes + v.tealVotes + v.yellowVotes + v.cyanVotes + v.deepBlueVotes) >= 2 && (v.magentaVotes + v.redVotes + v.purpleVotes) == 0;
                    break;

                case "Mg":
                    exactMatch = v.tealVotes > 0 && v.redVotes == 0 && v.orangeVotes == 0 && v.yellowVotes == 0 && v.purpleVotes == 0 && v.magentaVotes == 0;
                    if (!exactMatch && (v.greenVotes + v.cyanVotes) > 0 && v.redVotes == 0 && v.orangeVotes == 0 && v.yellowVotes == 0 && v.purpleVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.redVotes + v.orangeVotes + v.yellowVotes + v.purpleVotes + v.magentaVotes) >= 2 && (v.tealVotes + v.greenVotes + v.cyanVotes) == 0;
                    break;

                case "Cl":
                    exactMatch = v.greenVotes > 0 && v.redVotes == 0 && v.orangeVotes == 0 && v.purpleVotes == 0 && v.magentaVotes == 0;
                    if (!exactMatch && v.tealVotes > 0 && v.redVotes == 0 && v.purpleVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.redVotes + v.orangeVotes + v.purpleVotes + v.magentaVotes + v.deepBlueVotes) >= 2 && (v.greenVotes + v.tealVotes) == 0;
                    break;

                case "Na":
                    exactMatch = v.purpleVotes > 0 && v.greenVotes == 0 && v.tealVotes == 0 && v.redVotes == 0 && v.yellowVotes == 0;
                    if (!exactMatch && v.magentaVotes > 0 && v.greenVotes == 0 && v.yellowVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.greenVotes + v.tealVotes + v.yellowVotes + v.orangeVotes) >= 2 && (v.purpleVotes + v.magentaVotes) == 0;
                    break;

                case "H":
                    exactMatch = v.cyanVotes > 0 && v.redVotes == 0 && v.orangeVotes == 0 && v.greenVotes == 0 && v.purpleVotes == 0 && v.magentaVotes == 0;
                    if (!exactMatch && (v.deepBlueVotes + v.tealVotes) > 0 && v.redVotes == 0 && v.greenVotes == 0 && v.purpleVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.redVotes + v.orangeVotes + v.yellowVotes + v.greenVotes + v.purpleVotes + v.magentaVotes) >= 2 && (v.cyanVotes + v.deepBlueVotes + v.tealVotes) == 0;
                    break;

                case "N":
                    exactMatch = v.deepBlueVotes > 0 && v.redVotes == 0 && v.orangeVotes == 0 && v.greenVotes == 0 && v.purpleVotes == 0 && v.magentaVotes == 0;
                    if (!exactMatch && v.cyanVotes > 0 && v.redVotes == 0 && v.greenVotes == 0 && v.purpleVotes == 0 && !isDisputed)
                    {
                        fallbackVerified = true;
                    }
                    contradiction = (v.redVotes + v.orangeVotes + v.yellowVotes + v.greenVotes + v.purpleVotes + v.magentaVotes) >= 2 && (v.deepBlueVotes + v.cyanVotes) == 0;
                    break;

                case "C":
                    int vividTotal = v.VividTotal;
                    exactMatch = v.neutralDarkVotes > 0 && vividTotal == 0;
                    contradiction = vividTotal >= 2;
                    break;

                default:
                    exactMatch = true;
                    break;
            }
        }
    }
}
