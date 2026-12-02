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

            // Multi-molecule and named polyatomic products first
            if (formula == "CO2 + 2H2O")
            {
                BuildMethaneCombustionProducts(db);
                return;
            }
            if (formula == "NaCl + H2O")
            {
                BuildNeutralizationProducts(db);
                return;
            }
            if (formula == "NaOH")
            {
                BuildNaOHMolecule(db, moleculeRoot, Vector3.zero, 1f);
                return;
            }
            if (formula == "HNO3")
            {
                BuildHNO3Molecule(db, moleculeRoot, Vector3.zero, 1f);
                return;
            }
            if (formula == "NO2")
            {
                BuildNO2Molecule(db, moleculeRoot, Vector3.zero, 1f);
                return;
            }
            if (formula == "HCl")
            {
                BuildHClMolecule(db, moleculeRoot, Vector3.zero, 1f);
                return;
            }

            switch (r.geometry)
            {
                case MolecularGeometry.Bent:
                    BuildWaterMolecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                case MolecularGeometry.IonicLattice:
                    BuildNaClLattice(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                case MolecularGeometry.Linear:
                    BuildCO2Molecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                case MolecularGeometry.TrigonalPyramidal:
                    BuildNH3Molecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                case MolecularGeometry.Tetrahedral:
                    BuildCH4Molecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                case MolecularGeometry.DiatomicLinear:
                    BuildHClMolecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                case MolecularGeometry.TrigonalPlanar:
                    BuildNO2Molecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
                default:
                    BuildHClMolecule(db, moleculeRoot, Vector3.zero, 1f);
                    break;
            }
        }

        private Transform CreateSubGroup(string name, Transform parent, Vector3 localOffset, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.localScale = Vector3.one * scale;
            return go.transform;
        }

        private void BuildWaterMolecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("H2O", parent, offset, scale);

            var elO = db.GetElement("O");
            var elH = db.GetElement("H");

            Vector3 oPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere("Oxygen_Center", root, oPos, elO.visualRadius, elO.cpkColor);

            float rad = 52.25f * Mathf.Deg2Rad;
            float bondLen = 0.085f;

            Vector3 h1Pos = new Vector3(-Mathf.Sin(rad) * bondLen, -Mathf.Cos(rad) * bondLen * 0.65f, 0f);
            Vector3 h2Pos = new Vector3(Mathf.Sin(rad) * bondLen, -Mathf.Cos(rad) * bondLen * 0.65f, 0f);

            ProceduralMeshHelper.CreateSphere("Hydrogen_1", root, h1Pos, elH.visualRadius, elH.cpkColor);
            ProceduralMeshHelper.CreateSphere("Hydrogen_2", root, h2Pos, elH.visualRadius, elH.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("Bond_1", root, oPos, h1Pos, 0.012f, Color.white);
            ProceduralMeshHelper.CreateBondCylinder("Bond_2", root, oPos, h2Pos, 0.012f, Color.white);
        }

        private void BuildNaClLattice(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("NaCl", parent, offset, scale);

            var elNa = db.GetElement("Na");
            var elCl = db.GetElement("Cl");

            float half = 0.042f;
            Vector3 na1 = new Vector3(-half, half * 0.5f, 0f);
            Vector3 cl1 = new Vector3(half, half * 0.5f, 0f);
            Vector3 cl2 = new Vector3(-half, -half * 0.5f, 0f);
            Vector3 na2 = new Vector3(half, -half * 0.5f, 0f);

            ProceduralMeshHelper.CreateSphere("Sodium_1", root, na1, elNa.visualRadius * 0.72f, elNa.cpkColor);
            ProceduralMeshHelper.CreateSphere("Chloride_1", root, cl1, elCl.visualRadius * 0.75f, elCl.cpkColor);
            ProceduralMeshHelper.CreateSphere("Chloride_2", root, cl2, elCl.visualRadius * 0.75f, elCl.cpkColor);
            ProceduralMeshHelper.CreateSphere("Sodium_2", root, na2, elNa.visualRadius * 0.72f, elNa.cpkColor);

            Color bridgeCol = new Color(0.95f, 0.85f, 0.35f);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Top", root, na1, cl1, 0.010f, bridgeCol);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Bottom", root, cl2, na2, 0.010f, bridgeCol);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Left", root, na1, cl2, 0.010f, bridgeCol);
            ProceduralMeshHelper.CreateBondCylinder("IonicBridge_Right", root, cl1, na2, 0.010f, bridgeCol);
        }

        private void BuildCO2Molecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("CO2", parent, offset, scale);

            var elC = db.GetElement("C");
            var elO = db.GetElement("O");

            Vector3 cPos = Vector3.zero;
            float bondLen = 0.09f;
            Vector3 o1Pos = new Vector3(-bondLen, 0f, 0f);
            Vector3 o2Pos = new Vector3(bondLen, 0f, 0f);

            ProceduralMeshHelper.CreateSphere("Carbon_Center", root, cPos, elC.visualRadius, elC.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_Left", root, o1Pos, elO.visualRadius, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_Right", root, o2Pos, elO.visualRadius, elO.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("DoubleBond_L1", root, cPos + Vector3.forward * 0.008f, o1Pos + Vector3.forward * 0.008f, 0.008f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("DoubleBond_L2", root, cPos - Vector3.forward * 0.008f, o1Pos - Vector3.forward * 0.008f, 0.008f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("DoubleBond_R1", root, cPos + Vector3.forward * 0.008f, o2Pos + Vector3.forward * 0.008f, 0.008f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("DoubleBond_R2", root, cPos - Vector3.forward * 0.008f, o2Pos - Vector3.forward * 0.008f, 0.008f, Color.gray);
        }

        private void BuildNH3Molecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("NH3", parent, offset, scale);

            var elN = db.GetElement("N");
            var elH = db.GetElement("H");

            Vector3 nPos = new Vector3(0f, 0.04f, 0f);
            ProceduralMeshHelper.CreateSphere("Nitrogen_Apex", root, nPos, elN.visualRadius, elN.cpkColor);

            float baseRadius = 0.07f;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * (Mathf.PI * 2f / 3f);
                Vector3 hPos = new Vector3(Mathf.Cos(angle) * baseRadius, -0.02f, Mathf.Sin(angle) * baseRadius);
                ProceduralMeshHelper.CreateSphere($"Hydrogen_{i + 1}", root, hPos, elH.visualRadius, elH.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_{i + 1}", root, nPos, hPos, 0.01f, Color.white);
            }
        }

        private void BuildCH4Molecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("CH4", parent, offset, scale);

            var elC = db.GetElement("C");
            var elH = db.GetElement("H");

            Vector3 cPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere("Carbon_Center", root, cPos, elC.visualRadius, elC.cpkColor);

            float bondLen = 0.085f;
            Vector3[] dirs =
            {
                new Vector3( 1f,  1f,  1f).normalized,
                new Vector3( 1f, -1f, -1f).normalized,
                new Vector3(-1f,  1f, -1f).normalized,
                new Vector3(-1f, -1f,  1f).normalized
            };

            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 hPos = dirs[i] * bondLen;
                ProceduralMeshHelper.CreateSphere($"Hydrogen_{i + 1}", root, hPos, elH.visualRadius * 0.92f, elH.cpkColor);
                ProceduralMeshHelper.CreateBondCylinder($"Bond_{i + 1}", root, cPos, hPos, 0.010f, Color.white);
            }
        }

        private void BuildHClMolecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("HCl", parent, offset, scale);

            var elH = db.GetElement("H");
            var elCl = db.GetElement("Cl");

            Vector3 hPos = new Vector3(-0.045f, 0f, 0f);
            Vector3 clPos = new Vector3(0.045f, 0f, 0f);

            ProceduralMeshHelper.CreateSphere("Hydrogen", root, hPos, elH.visualRadius, elH.cpkColor);
            ProceduralMeshHelper.CreateSphere("Chlorine", root, clPos, elCl.visualRadius, elCl.cpkColor);
            ProceduralMeshHelper.CreateBondCylinder("PolarBond", root, hPos, clPos, 0.012f, Color.white);
        }

        private void BuildNO2Molecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("NO2", parent, offset, scale);

            var elN = db.GetElement("N");
            var elO = db.GetElement("O");

            Vector3 nPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere("Nitrogen_Center", root, nPos, elN.visualRadius, elN.cpkColor);

            float rad = 67f * Mathf.Deg2Rad;
            float bondLen = 0.085f;
            Vector3 o1 = new Vector3(-Mathf.Sin(rad) * bondLen, -Mathf.Cos(rad) * bondLen * 0.5f, 0f);
            Vector3 o2 = new Vector3(Mathf.Sin(rad) * bondLen, -Mathf.Cos(rad) * bondLen * 0.5f, 0f);

            ProceduralMeshHelper.CreateSphere("Oxygen_1", root, o1, elO.visualRadius, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_2", root, o2, elO.visualRadius, elO.cpkColor);
            ProceduralMeshHelper.CreateBondCylinder("ResBond_1", root, nPos, o1, 0.012f, new Color(0.55f, 0.85f, 1f));
            ProceduralMeshHelper.CreateBondCylinder("ResBond_2", root, nPos, o2, 0.012f, new Color(0.55f, 0.85f, 1f));
        }

        private void BuildNaOHMolecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("NaOH", parent, offset, scale);

            var elNa = db.GetElement("Na");
            var elO = db.GetElement("O");
            var elH = db.GetElement("H");

            Vector3 naPos = new Vector3(-0.075f, 0f, 0f);
            Vector3 oPos = new Vector3(0.015f, 0f, 0f);
            Vector3 hPos = new Vector3(0.085f, 0.03f, 0f);

            ProceduralMeshHelper.CreateSphere("Sodium_Ion", root, naPos, elNa.visualRadius * 0.85f, elNa.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_OH", root, oPos, elO.visualRadius, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Hydrogen_OH", root, hPos, elH.visualRadius, elH.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("IonicBridge", root, naPos, oPos, 0.012f, new Color(0.95f, 0.85f, 0.35f));
            ProceduralMeshHelper.CreateBondCylinder("CovalentOH", root, oPos, hPos, 0.011f, Color.white);
        }

        private void BuildHNO3Molecule(ChemistryDatabase db, Transform parent, Vector3 offset, float scale)
        {
            var root = offset == Vector3.zero && Mathf.Approximately(scale, 1f)
                ? parent
                : CreateSubGroup("HNO3", parent, offset, scale);

            var elN = db.GetElement("N");
            var elO = db.GetElement("O");
            var elH = db.GetElement("H");

            Vector3 nPos = Vector3.zero;
            ProceduralMeshHelper.CreateSphere("Nitrogen_Center", root, nPos, elN.visualRadius * 0.9f, elN.cpkColor);

            float bondLen = 0.075f;
            Vector3 o1 = new Vector3(0f, bondLen, 0f);
            Vector3 o2 = new Vector3(-bondLen * 0.866f, -bondLen * 0.5f, 0f);
            Vector3 o3 = new Vector3(bondLen * 0.866f, -bondLen * 0.5f, 0f);
            Vector3 hPos = o3 + new Vector3(0.052f, 0.015f, 0f);

            ProceduralMeshHelper.CreateSphere("Oxygen_1", root, o1, elO.visualRadius * 0.85f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_2", root, o2, elO.visualRadius * 0.85f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Oxygen_3", root, o3, elO.visualRadius * 0.85f, elO.cpkColor);
            ProceduralMeshHelper.CreateSphere("Hydrogen", root, hPos, elH.visualRadius * 0.85f, elH.cpkColor);

            ProceduralMeshHelper.CreateBondCylinder("Bond_N_O1", root, nPos, o1, 0.011f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("Bond_N_O2", root, nPos, o2, 0.011f, Color.gray);
            ProceduralMeshHelper.CreateBondCylinder("Bond_N_O3", root, nPos, o3, 0.011f, Color.white);
            ProceduralMeshHelper.CreateBondCylinder("Bond_O3_H", root, o3, hPos, 0.010f, Color.white);
        }

        private void BuildMethaneCombustionProducts(ChemistryDatabase db)
        {
            // CO2 + 2 H2O side-by-side
            BuildCO2Molecule(db, moleculeRoot, new Vector3(-0.085f, 0.015f, 0f), 0.72f);
            BuildWaterMolecule(db, moleculeRoot, new Vector3(0.075f, 0.03f, 0.045f), 0.68f);
            BuildWaterMolecule(db, moleculeRoot, new Vector3(0.075f, -0.025f, -0.045f), 0.68f);
        }

        private void BuildNeutralizationProducts(ChemistryDatabase db)
        {
            // NaCl + H2O side-by-side
            BuildNaClLattice(db, moleculeRoot, new Vector3(-0.08f, 0f, 0f), 0.75f);
            BuildWaterMolecule(db, moleculeRoot, new Vector3(0.08f, 0.01f, 0f), 0.78f);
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
