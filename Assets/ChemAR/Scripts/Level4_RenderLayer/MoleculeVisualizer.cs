using ChemAR.Chemistry;
using ChemAR.Core;
using ChemAR.UI;
using UnityEngine;

namespace ChemAR.Render
{
    public class MoleculeVisualizer : MonoBehaviour
    {
        [SerializeField] private float rotationSpeed = 22f;

        private ReactionData reaction;
        private Transform moleculeRoot;
        private TextMesh formulaLabel;
        private GameObject formulaBadge;

        public ReactionData Reaction => reaction;

        public void Initialize(ReactionData reactionData, Vector3 worldPosition)
        {
            this.reaction = reactionData;
            transform.position = worldPosition;
            transform.localScale = Vector3.one * ChemARUIManager.CurrentScale;

            var rootGo = new GameObject("MoleculeRoot");
            moleculeRoot = rootGo.transform;
            moleculeRoot.SetParent(transform, false);
            moleculeRoot.localPosition = new Vector3(0f, 0.06f, 0f);

            BuildGeometry(reactionData);
            CreateFloatingLabel(reactionData);

            moleculeRoot.localScale = Vector3.one * 0.58f;
        }

        private void BuildGeometry(ReactionData r)
        {
            var db = ChemistryDatabase.Instance;
            string formula = (r.productFormula ?? string.Empty).Trim();

            switch (formula)
            {
                case "CO2 + 2H2O":
                    BuildLinearTriatomic(db, moleculeRoot, "C", "O", doubleBond: true, new Vector3(-0.085f, 0.015f, 0f), 0.72f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.075f, 0.03f, 0.045f), 0.68f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.075f, -0.025f, -0.045f), 0.68f);
                    return;
                case "NaCl + H2O":
                    BuildBinaryIonicLattice(db, moleculeRoot, "Na", "Cl", new Vector3(-0.08f, 0f, 0f), 0.75f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.08f, 0.01f, 0f), 0.78f);
                    return;
                case "CaCl2 + 2H2O":
                    BuildLinearTriatomic(db, moleculeRoot, "Ca", "Cl", doubleBond: false, new Vector3(-0.085f, 0.01f, 0f), 0.72f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.078f, 0.03f, 0.042f), 0.66f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.078f, -0.025f, -0.042f), 0.66f);
                    return;
                case "Na2SO4 + 2H2O":
                    BuildNa2SO4Molecule(db, moleculeRoot, new Vector3(-0.085f, 0.01f, 0f), 0.68f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.085f, 0.03f, 0.042f), 0.66f);
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, new Vector3(0.085f, -0.025f, -0.042f), 0.66f);
                    return;
                case "H2O":
                    BuildBentTriatomic(db, moleculeRoot, "O", "H", 104.5f, Vector3.zero, 1f);
                    return;
                case "SO2":
                    BuildBentTriatomic(db, moleculeRoot, "S", "O", 119f, Vector3.zero, 1f);
                    return;
                case "H2S":
                    BuildBentTriatomic(db, moleculeRoot, "S", "H", 92.1f, Vector3.zero, 1f);
                    return;
                case "ClO2":
                    BuildBentTriatomic(db, moleculeRoot, "Cl", "O", 117.5f, Vector3.zero, 1f);
                    return;
                case "NO2":
                    BuildBentTriatomic(db, moleculeRoot, "N", "O", 134f, Vector3.zero, 1f);
                    return;
                case "CO2":
                    BuildLinearTriatomic(db, moleculeRoot, "C", "O", doubleBond: true, Vector3.zero, 1f);
                    return;
                case "MgCl2":
                    BuildLinearTriatomic(db, moleculeRoot, "Mg", "Cl", doubleBond: false, Vector3.zero, 1f);
                    return;
                case "CaCl2":
                    BuildLinearTriatomic(db, moleculeRoot, "Ca", "Cl", doubleBond: false, Vector3.zero, 1f);
                    return;
                case "NaCl":
                    BuildBinaryIonicLattice(db, moleculeRoot, "Na", "Cl", Vector3.zero, 1f);
                    return;
                case "FeS":
                    BuildBinaryIonicLattice(db, moleculeRoot, "Fe", "S", Vector3.zero, 1f);
                    return;
                case "MgO":
                    BuildBinaryIonicLattice(db, moleculeRoot, "Mg", "O", Vector3.zero, 1f);
                    return;
                case "CaO":
                    BuildBinaryIonicLattice(db, moleculeRoot, "Ca", "O", Vector3.zero, 1f);
                    return;
                case "CH4":
                    BuildTetrahedralCenter(db, moleculeRoot, "C", "H", Vector3.zero, 1f);
                    return;
                case "H2SO4":
                    BuildH2SO4Molecule(db, moleculeRoot);
                    return;
                case "NH3":
                    BuildNH3Molecule(db, moleculeRoot);
                    return;
                case "HCl":
                    BuildDiatomicPair(db, moleculeRoot, "H", "Cl");
                    return;
                case "NaOH":
                    BuildNaOHMolecule(db, moleculeRoot);
                    return;
                case "HNO3":
                    BuildPlanarAX3WithH(db, moleculeRoot, "N", "O", "H");
                    return;
                case "CaCO3":
                    BuildCaCO3Molecule(db, moleculeRoot);
                    return;
                case "Fe2O3":
                    BuildFe2O3Molecule(db, moleculeRoot);
                    return;
                case "FeCl3":
                    BuildTrigonalPlanarAX3(db, moleculeRoot, "Fe", "Cl");
                    return;
            }

            // Smart generic fallback using actual reactant elements
            if (r.reactants != null && r.reactants.Count >= 2)
            {
                BuildDiatomicPair(db, moleculeRoot, r.reactants[0].elementSymbol, r.reactants[1].elementSymbol);
            }
            else
            {
                BuildDiatomicPair(db, moleculeRoot, "H", "O");
            }
        }

        private Transform CreateSubGroup(string name, Transform parent, Vector3 localOffset, float scale)
        {
            if (localOffset == Vector3.zero && Mathf.Approximately(scale, 1f)) return parent;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.localScale = Vector3.one * scale;
            return go.transform;
        }

        private void BuildBentTriatomic(ChemistryDatabase db, Transform parent, string centerSym, string wingSym, float angleDeg, Vector3 offset, float scale)
        {
            var root = CreateSubGroup($"{centerSym}{wingSym}2", parent, offset, scale);
            var elC = db.GetElement(centerSym);
            var elW = db.GetElement(wingSym);
            if (elC == null || elW == null) return;

            Vector3 cPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere($"{centerSym}_Center", root, cPos, elC.visualRadius * 0.62f, elC.cpkColor);

            float halfRad = (angleDeg * 0.5f) * Mathf.Deg2Rad;
            float bondLen = 0.095f;
            Vector3 w1 = new Vector3(-Mathf.Sin(halfRad) * bondLen, -Mathf.Cos(halfRad) * bondLen, 0f);
            Vector3 w2 = new Vector3( Mathf.Sin(halfRad) * bondLen, -Mathf.Cos(halfRad) * bondLen, 0f);

            ProceduralMeshHelper.CreateSphere($"{wingSym}_1", root, w1, elW.visualRadius * 0.62f, elW.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{wingSym}_2", root, w2, elW.visualRadius * 0.62f, elW.cpkColor);
            ProceduralMeshHelper.CreateBondCylinder("Bond_1", root, cPos, w1, 0.011f, Color.white);
            ProceduralMeshHelper.CreateBondCylinder("Bond_2", root, cPos, w2, 0.011f, Color.white);
        }

        private void BuildLinearTriatomic(ChemistryDatabase db, Transform parent, string centerSym, string wingSym, bool doubleBond, Vector3 offset, float scale)
        {
            var root = CreateSubGroup($"{centerSym}{wingSym}2", parent, offset, scale);
            var elC = db.GetElement(centerSym);
            var elW = db.GetElement(wingSym);
            if (elC == null || elW == null) return;

            Vector3 cPos = Vector3.zero;
            float bondLen = 0.105f;
            Vector3 w1 = new Vector3(-bondLen, 0f, 0f);
            Vector3 w2 = new Vector3( bondLen, 0f, 0f);

            ProceduralMeshHelper.CreateSphere($"{centerSym}_Center", root, cPos, elC.visualRadius * 0.62f, elC.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{wingSym}_Left", root, w1, elW.visualRadius * 0.62f, elW.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{wingSym}_Right", root, w2, elW.visualRadius * 0.62f, elW.cpkColor);

            if (doubleBond)
            {
                ProceduralMeshHelper.CreateBondCylinder("DoubleBond_L1", root, cPos + Vector3.forward * 0.008f, w1 + Vector3.forward * 0.008f, 0.008f, Color.gray);
                ProceduralMeshHelper.CreateBondCylinder("DoubleBond_L2", root, cPos - Vector3.forward * 0.008f, w1 - Vector3.forward * 0.008f, 0.008f, Color.gray);
                ProceduralMeshHelper.CreateBondCylinder("DoubleBond_R1", root, cPos + Vector3.forward * 0.008f, w2 + Vector3.forward * 0.008f, 0.008f, Color.gray);
                ProceduralMeshHelper.CreateBondCylinder("DoubleBond_R2", root, cPos - Vector3.forward * 0.008f, w2 - Vector3.forward * 0.008f, 0.008f, Color.gray);
            }
            else
            {
                Color bondCol = new Color(0.92f, 0.85f, 0.45f);
                ProceduralMeshHelper.CreateBondCylinder("Bond_L", root, cPos, w1, 0.011f, bondCol);
                ProceduralMeshHelper.CreateBondCylinder("Bond_R", root, cPos, w2, 0.011f, bondCol);
            }
        }

        private void BuildBinaryIonicLattice(ChemistryDatabase db, Transform parent, string catSym, string anSym, Vector3 offset, float scale)
        {
            var root = CreateSubGroup($"{catSym}{anSym}", parent, offset, scale);
            var elA = db.GetElement(catSym);
            var elB = db.GetElement(anSym);
            if (elA == null || elB == null) return;

            float half = 0.055f; // 11 cm center-to-center in X and Y so spheres never overlap and ionic bridges stay visible
            Vector3 a1 = new Vector3(-half,  half, 0f);
            Vector3 b1 = new Vector3( half,  half, 0f);
            Vector3 b2 = new Vector3(-half, -half, 0f);
            Vector3 a2 = new Vector3( half, -half, 0f);

            ProceduralMeshHelper.CreateSphere($"{catSym}_1", root, a1, elA.visualRadius * 0.54f, elA.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{anSym}_1", root, b1, elB.visualRadius * 0.54f, elB.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{anSym}_2", root, b2, elB.visualRadius * 0.54f, elB.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{catSym}_2", root, a2, elA.visualRadius * 0.54f, elA.cpkColor);

            Color bridgeCol = new Color(0.95f, 0.85f, 0.35f);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Top", root, a1, b1, 0.011f, bridgeCol);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Bottom", root, b2, a2, 0.011f, bridgeCol);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Left", root, a1, b2, 0.011f, bridgeCol);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Right", root, b1, a2, 0.011f, bridgeCol);
        }

        private void BuildTetrahedralCenter(ChemistryDatabase db, Transform parent, string centerSym, string wingSym, Vector3 offset, float scale)
        {
            var root = CreateSubGroup($"{centerSym}{wingSym}4", parent, offset, scale);
            var elC = db.GetElement(centerSym);
            var elW = db.GetElement(wingSym);
            if (elC == null || elW == null) return;

            Vector3 cPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere($"{centerSym}_Center", root, cPos, elC.visualRadius * 0.62f, elC.cpkColor);

            float bondLen = 0.088f;
            Vector3[] dirs =
            {
                new Vector3( 1f,  1f,  1f).normalized,
                new Vector3( 1f, -1f, -1f).normalized,
                new Vector3(-1f,  1f, -1f).normalized,
                new Vector3(-1f, -1f,  1f).normalized
            };

            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 wPos = dirs[i] * bondLen;
                ProceduralMeshHelper.CreateSphere($"{wingSym}_{i + 1}", root, wPos, elW.visualRadius * 0.62f, elW.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_{i + 1}", root, cPos, wPos, 0.010f, Color.white);
            }
        }

        private void BuildNH3Molecule(ChemistryDatabase db, Transform parent)
        {
            var elN = db.GetElement("N");
            var elH = db.GetElement("H");

            Vector3 nPos = new Vector3(0f, 0.04f, 0f);
            ProceduralMeshHelper.CreateSphere("Nitrogen_Apex", parent, nPos, elN.visualRadius * 0.62f, elN.cpkColor);

            float baseRadius = 0.072f;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * (Mathf.PI * 2f / 3f);
                Vector3 hPos = new Vector3(Mathf.Cos(angle) * baseRadius, -0.02f, Mathf.Sin(angle) * baseRadius);
                ProceduralMeshHelper.CreateSphere($"Hydrogen_{i + 1}", parent, hPos, elH.visualRadius * 0.62f, elH.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_{i + 1}", parent, nPos, hPos, 0.01f, Color.white);
            }
        }

        private void BuildDiatomicPair(ChemistryDatabase db, Transform parent, string symA, string symB)
        {
            var elA = db.GetElement(symA);
            var elB = db.GetElement(symB);
            if (elA == null || elB == null) return;

            Vector3 pA = new Vector3(-0.055f, 0f, 0f);
            Vector3 pB = new Vector3( 0.055f, 0f, 0f);

            ProceduralMeshHelper.CreateSphere(symA, parent, pA, elA.visualRadius * 0.65f, elA.cpkColor);
            ProceduralMeshHelper.CreateSphere(symB, parent, pB, elB.visualRadius * 0.65f, elB.cpkColor);
            ProceduralMeshHelper.CreateBondCylinder("Bond", parent, pA, pB, 0.012f, Color.white);
        }

        private void BuildNaOHMolecule(ChemistryDatabase db, Transform parent)
        {
            var elNa = db.GetElement("Na");
            var elO = db.GetElement("O");
            var elH = db.GetElement("H");

            Vector3 naPos = new Vector3(-0.088f, 0f, 0f);
            Vector3 oPos = new Vector3(0.015f, 0f, 0f);
            Vector3 hPos = new Vector3(0.095f, 0.035f, 0f);

            ProceduralMeshHelper.CreateSphere("Sodium_Ion", parent, naPos, elNa.visualRadius * 0.60f, elNa.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_OH", parent, oPos, elO.visualRadius * 0.62f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Hydrogen_OH", parent, hPos, elH.visualRadius * 0.65f, elH.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("IonicBridge", parent, naPos, oPos, 0.012f, new Color(0.95f, 0.85f, 0.35f));
            ProceduralMeshHelper.CreateBondCylinder("CovalentOH", parent, oPos, hPos, 0.011f, Color.white);
        }

        private void BuildPlanarAX3WithH(ChemistryDatabase db, Transform parent, string centerSym, string outerSym, string hSym)
        {
            var elC = db.GetElement(centerSym);
            var elO = db.GetElement(outerSym);
            var elH = db.GetElement(hSym);

            Vector3 cPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere(centerSym, parent, cPos, elC.visualRadius * 0.62f, elC.cpkColor);

            float bondLen = 0.085f;
            Vector3 o1 = new Vector3(0f, bondLen, 0f);
            Vector3 o2 = new Vector3(-bondLen * 0.866f, -bondLen * 0.5f, 0f);
            Vector3 o3 = new Vector3( bondLen * 0.866f, -bondLen * 0.5f, 0f);
            Vector3 hPos = o3 + new Vector3(0.062f, 0.018f, 0f);

            ProceduralMeshHelper.CreateSphere($"{outerSym}_1", parent, o1, elO.visualRadius * 0.60f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{outerSym}_2", parent, o2, elO.visualRadius * 0.60f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere($"{outerSym}_3", parent, o3, elO.visualRadius * 0.60f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere(hSym, parent, hPos, elH.visualRadius * 0.62f, elH.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("Bond_1", parent, cPos, o1, 0.011f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("Bond_2", parent, cPos, o2, 0.011f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("Bond_3", parent, cPos, o3, 0.011f, Color.white);
            ProceduralMeshHelper.CreateBondCylinder("Bond_H", parent, o3, hPos, 0.010f, Color.white);
        }

        private void BuildH2SO4Molecule(ChemistryDatabase db, Transform parent)
        {
            var elS = db.GetElement("S");
            var elO = db.GetElement("O");
            var elH = db.GetElement("H");

            Vector3 sPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere("Sulfur_Center", parent, sPos, elS.visualRadius * 0.64f, elS.cpkColor);

            float bondLen = 0.082f;
            Vector3[] dirs =
            {
                new Vector3( 1f,  1f,  1f).normalized,
                new Vector3( 1f, -1f, -1f).normalized,
                new Vector3(-1f,  1f, -1f).normalized,
                new Vector3(-1f, -1f,  1f).normalized
            };

            for (int i = 0; i < 4; i++)
            {
                Vector3 oPos = dirs[i] * bondLen;
                ProceduralMeshHelper.CreateSphere($"Oxygen_{i + 1}", parent, oPos, elO.visualRadius * 0.62f, elO.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_SO_{i + 1}", parent, sPos, oPos, 0.010f, i < 2 ? Color.gray : Color.white);
                if (i >= 2)
                {
                    Vector3 hPos = oPos + dirs[i] * 0.052f;
                    ProceduralMeshHelper.CreateSphere($"Hydrogen_{i - 1}", parent, hPos, elH.visualRadius * 0.62f, elH.cpkColor);
                    ProceduralMeshHelper.CreateBondCylinder($"Bond_OH_{i - 1}", parent, oPos, hPos, 0.009f, Color.white);
                }
            }
        }

        private void BuildNa2SO4Molecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = CreateSubGroup("Na2SO4", parent, offset, scale);
            var elS = db.GetElement("S");
            var elO = db.GetElement("O");
            var elNa = db.GetElement("Na");
            if (elS == null || elO == null || elNa == null) return;

            Vector3 sPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere("Sulfur_Center", root, sPos, elS.visualRadius * 0.62f, elS.cpkColor);

            float bondLenSO = 0.082f;
            float bondLenONa = 0.082f;
            Vector3[] dirs =
            {
                new Vector3( 1f,  1f,  1f).normalized,
                new Vector3( 1f, -1f, -1f).normalized,
                new Vector3(-1f,  1f, -1f).normalized,
                new Vector3(-1f, -1f,  1f).normalized
            };

            Color ionicCol = new Color(0.75f, 0.85f, 1f);
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 oPos = dirs[i] * bondLenSO;
                ProceduralMeshHelper.CreateSphere($"Oxygen_{i + 1}", root, oPos, elO.visualRadius * 0.60f, elO.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_SO_{i + 1}", root, sPos, oPos, 0.010f, i < 2 ? Color.gray : Color.white);
                if (i >= 2)
                {
                    Vector3 naPos = oPos + dirs[i] * bondLenONa;
                    ProceduralMeshHelper.CreateSphere($"Sodium_{i - 1}", root, naPos, elNa.visualRadius * 0.56f, elNa.cpkColor);
                    ProceduralMeshHelper.CreateBondCylinder($"Ionic_ONa_{i - 1}", root, oPos, naPos, 0.009f, ionicCol);
                }
            }
        }

        private void BuildTrigonalPlanarAX3(ChemistryDatabase db, Transform parent, string centerSym, string outerSym)
        {
            var elC = db.GetElement(centerSym);
            var elO = db.GetElement(outerSym);
            if (elC == null || elO == null) return;

            Vector3 cPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere(centerSym, parent, cPos, elC.visualRadius * 0.60f, elC.cpkColor);

            float bondLen = 0.095f;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * (Mathf.PI * 2f / 3f) + Mathf.PI * 0.5f;
                Vector3 oPos = new Vector3(Mathf.Cos(angle) * bondLen, Mathf.Sin(angle) * bondLen, 0f);
                ProceduralMeshHelper.CreateSphere($"{outerSym}_{i + 1}", parent, oPos, elO.visualRadius * 0.60f, elO.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_{i + 1}", parent, cPos, oPos, 0.011f, Color.white);
            }
        }

        private void BuildCaCO3Molecule(ChemistryDatabase db, Transform parent)
        {
            var elCa = db.GetElement("Ca");
            var elC = db.GetElement("C");
            var elO = db.GetElement("O");

            Vector3 caPos = new Vector3(-0.10f, 0f, 0f);
            Vector3 cPos = new Vector3(0.04f, 0f, 0f);

            ProceduralMeshHelper.CreateSphere("Calcium_Ion", parent, caPos, elCa.visualRadius * 0.58f, elCa.cpkColor);
            ProceduralMeshHelper.CreateSphere("Carbon_Center", parent, cPos, elC.visualRadius * 0.58f, elC.cpkColor);

            float bondLen = 0.08f;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * (Mathf.PI * 2f / 3f);
                Vector3 oPos = cPos + new Vector3(Mathf.Cos(angle) * bondLen, Mathf.Sin(angle) * bondLen, 0f);
                ProceduralMeshHelper.CreateSphere($"Oxygen_{i + 1}", parent, oPos, elO.visualRadius * 0.58f, elO.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_CO_{i + 1}", parent, cPos, oPos, 0.010f, Color.gray);
            }

            ProceduralMeshHelper.CreateBondCylinder("IonicBridge", parent, caPos, cPos, 0.010f, new Color(0.95f, 0.85f, 0.35f));
        }

        private void BuildFe2O3Molecule(ChemistryDatabase db, Transform parent)
        {
            var elFe = db.GetElement("Fe");
            var elO = db.GetElement("O");

            Vector3 fe1 = new Vector3(-0.065f, 0f, 0f);
            Vector3 fe2 = new Vector3( 0.065f, 0f, 0f);
            Vector3 oMid = new Vector3(0f, 0.045f, 0f);
            Vector3 oL = new Vector3(-0.135f, -0.032f, 0f);
            Vector3 oR = new Vector3( 0.135f, -0.032f, 0f);

            ProceduralMeshHelper.CreateSphere("Fe_1", parent, fe1, elFe.visualRadius * 0.58f, elFe.cpkColor);
            ProceduralMeshHelper.CreateSphere("Fe_2", parent, fe2, elFe.visualRadius * 0.58f, elFe.cpkColor);
            ProceduralMeshHelper.CreateSphere("O_Bridge", parent, oMid, elO.visualRadius * 0.58f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("O_Left", parent, oL, elO.visualRadius * 0.58f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("O_Right", parent, oR, elO.visualRadius * 0.58f, elO.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("Bond_1", parent, fe1, oMid, 0.010f, Color.white);
            ProceduralMeshHelper.CreateBondCylinder("Bond_2", parent, fe2, oMid, 0.010f, Color.white);
            ProceduralMeshHelper.CreateBondCylinder("Bond_3", parent, fe1, oL, 0.010f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("Bond_4", parent, fe2, oR, 0.010f, Color.gray);
        }

        private void CreateFloatingLabel(ReactionData r)
        {
            formulaBadge = new GameObject("ProductFormulaBadge");
            formulaBadge.transform.SetParent(moleculeRoot, false);
            formulaBadge.transform.localPosition = new Vector3(0f, 0.095f, 0f);

            var textGo = new GameObject("LabelText");
            textGo.transform.SetParent(formulaBadge.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            textGo.transform.localScale = Vector3.one * 0.0045f;

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null)
            {
                try { defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch {}
            }

            formulaLabel = textGo.AddComponent<TextMesh>();
            formulaLabel.font = defaultFont;
            var mr = textGo.GetComponent<MeshRenderer>();
            if (mr != null && defaultFont != null)
            {
                mr.sharedMaterial = defaultFont.material;
            }

            string thermoStr = r.deltaEnthalpy < 0
                ? $"<color=#FF6633>ΔH = {r.deltaEnthalpy} kJ/mol [Exotermică]</color>"
                : $"<color=#33CCFF>ΔH = +{r.deltaEnthalpy} kJ/mol [Endotermică]</color>";
            formulaLabel.text = $"<b><size=30>{r.productFormula}</size></b>\n<size=20>{r.productName}</size>\n<size=15>{thermoStr}</size>";
            formulaLabel.alignment = TextAlignment.Center;
            formulaLabel.anchor = TextAnchor.MiddleCenter;
            formulaLabel.fontSize = 28;
            formulaLabel.color = Color.white;
        }

        private void Update()
        {
            if (moleculeRoot == null) return;

            moleculeRoot.localPosition = new Vector3(0f, 0.06f, 0f);
            moleculeRoot.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.Self);

            if (formulaBadge != null && Camera.main != null)
            {
                var cam = Camera.main;
                Vector3 badgePos = moleculeRoot.position
                                 + cam.transform.up * (0.085f * ChemARUIManager.CurrentScale)
                                 - cam.transform.forward * (0.012f * ChemARUIManager.CurrentScale);
                formulaBadge.transform.position = badgePos;
                Vector3 toCam = badgePos - cam.transform.position;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    formulaBadge.transform.rotation = Quaternion.LookRotation(toCam, cam.transform.up);
                }
            }
        }
    }
}
