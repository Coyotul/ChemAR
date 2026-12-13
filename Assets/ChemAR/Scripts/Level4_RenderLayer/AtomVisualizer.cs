using ChemAR.Core;
using ChemAR.UI;
using UnityEngine;

namespace ChemAR.Render
{
    [DefaultExecutionOrder(50)]
    public class AtomVisualizer : MonoBehaviour
    {
        [Header("Floating Configuration")]
        [SerializeField] private float hoverHeight = 0.025f; // 2.5 cm directly out from card surface

        private ElementData element;
        private Transform visualRoot;
        private GameObject atomSphere;
        private GameObject billboardBadge;
        private float currentRadius = 0.024f;
        private bool isReacting;

        public string Symbol => element?.symbol;
        public ElementData Element => element;
        public float DisplayRadius => currentRadius;

        public static float GetProportionalDisplayRadius(ElementData elementData)
        {
            float baseRadius = elementData != null ? elementData.visualRadius : 0.048f;
            return Mathf.Clamp(baseRadius * 0.52f, 0.015f, 0.042f);
        }

        public void Initialize(ElementData elementData)
        {
            this.element = elementData;

            transform.localScale = Vector3.one * ChemARUIManager.CurrentScale;

            // Remove ALL pre-existing/pre-baked children (prevents orphaned flat badges cutting through the atom)
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child != null)
                {
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }
            visualRoot = null;
            billboardBadge = null;

            // 1. Proportional CPK Element Sphere radius (reflects real atomic radius differences, e.g. H vs Na/Fe)
            currentRadius = GetProportionalDisplayRadius(elementData);

            // 2. Visual Root container on card
            var rootGo = new GameObject("VisualRoot");
            visualRoot = rootGo.transform;
            visualRoot.SetParent(transform, false);
            visualRoot.localPosition = new Vector3(0f, Mathf.Max(hoverHeight, currentRadius + 0.004f), 0f);
            visualRoot.localRotation = Quaternion.identity;

            atomSphere = ProceduralMeshHelper.CreateSphere("Nucleus", visualRoot, Vector3.zero, currentRadius, elementData.cpkColor);

            // 3. Crisp, upright Billboard Badge facing the camera cleanly
            CreateBillboardBadge(elementData, currentRadius);
        }

        private void CreateBillboardBadge(ElementData el, float nucleusRadius)
        {
            billboardBadge = new GameObject("BillboardBadge");
            billboardBadge.transform.SetParent(visualRoot, false);
            billboardBadge.transform.localPosition = new Vector3(0f, nucleusRadius + 0.036f, 0f);

            var canvas = billboardBadge.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 20;

            var scaler = billboardBadge.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 100;

            var rt = billboardBadge.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(340f, 118f);
            rt.localScale = Vector3.one * 0.00028f;

            // High-contrast dark backdrop panel
            var panelGo = new GameObject("Panel");
            panelGo.transform.SetParent(billboardBadge.transform, false);
            var panelImg = panelGo.AddComponent<UnityEngine.UI.Image>();
            panelImg.color = new Color(0.05f, 0.08f, 0.14f, 0.94f);
            var panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;

            // Accent bar at TOP of the badge
            var barGo = new GameObject("AccentBar");
            barGo.transform.SetParent(panelGo.transform, false);
            var barImg = barGo.AddComponent<UnityEngine.UI.Image>();
            Color accentCol = (el.symbol == "H") ? new Color(0.0f, 0.70f, 0.93f) : el.cpkColor;
            // Brighten Carbon accent slightly so it reads well on dark panel
            if (el.symbol == "C") accentCol = new Color(0.65f, 0.70f, 0.78f);
            barImg.color = accentCol;
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.90f);
            barRt.anchorMax = Vector2.one;
            barRt.sizeDelta = Vector2.zero;

            Font defaultFont = null;
            try { defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch {}
            if (defaultFont == null)
            {
                try { defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch {}
            }
            if (defaultFont == null)
            {
                try { defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 16); } catch {}
            }

            // Main Title (Element Name + Symbol)
            var titleGo = new GameObject("TitleText");
            titleGo.transform.SetParent(panelGo.transform, false);
            var titleTxt = titleGo.AddComponent<UnityEngine.UI.Text>();
            titleTxt.font = defaultFont;
            titleTxt.fontSize = 36;
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.supportRichText = true;
            titleTxt.resizeTextForBestFit = true;
            titleTxt.resizeTextMinSize = 20;
            titleTxt.resizeTextMaxSize = 36;

            string titleHex = (el.symbol == "H") ? "#38BDF8" : "#" + ColorUtility.ToHtmlStringRGB(accentCol);
            titleTxt.text = $"<b><color={titleHex}>{el.name.ToUpperInvariant()}</color> ({el.symbol})</b>";

            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.05f, 0.42f);
            titleRt.anchorMax = new Vector2(0.95f, 0.89f);
            titleRt.sizeDelta = Vector2.zero;

            // Subtitle (Valence, Atomic Number Z, Mass)
            var subGo = new GameObject("SubText");
            subGo.transform.SetParent(panelGo.transform, false);
            var subTxt = subGo.AddComponent<UnityEngine.UI.Text>();
            subTxt.font = defaultFont;
            subTxt.fontSize = 21;
            subTxt.alignment = TextAnchor.MiddleCenter;
            subTxt.color = new Color(0.90f, 0.94f, 1.0f);
            subTxt.text = $"Valență: <b>{el.standardValence}</b>  •  Z = {el.atomicNumber}  •  {el.atomicMass:F1} u";
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.04f, 0.06f);
            subRt.anchorMax = new Vector2(0.96f, 0.42f);
            subRt.sizeDelta = Vector2.zero;

            UpdateBillboardTransform();
        }

        public void SetReactingState(bool reacting)
        {
            this.isReacting = reacting;
            if (visualRoot != null)
            {
                visualRoot.gameObject.SetActive(!reacting);
            }
        }

        private void LateUpdate()
        {
            if (visualRoot == null || !visualRoot.gameObject.activeInHierarchy) return;
            UpdateBillboardTransform();
        }

        private void UpdateBillboardTransform()
        {
            if (billboardBadge == null || Camera.main == null) return;

            var cam = Camera.main;
            float verticalOffset = (currentRadius + 0.036f) * ChemARUIManager.CurrentScale;
            // Place cleanly above the sphere relative to the screen's up vector, and slightly towards camera so it never clips into vertical cards
            Vector3 targetPos = visualRoot.position
                              + cam.transform.up * verticalOffset
                              - cam.transform.forward * (0.014f * ChemARUIManager.CurrentScale);

            billboardBadge.transform.position = targetPos;

            // WorldSpace UI Canvas front faces -Z; LookRotation(awayFromCamera, cam.up) keeps text 100% upright & facing camera
            // regardless of whether the card is flat on a desk or vertical on a monitor!
            Vector3 lookAway = targetPos - cam.transform.position;
            if (lookAway.sqrMagnitude > 0.0001f)
            {
                billboardBadge.transform.rotation = Quaternion.LookRotation(lookAway, cam.transform.up);
            }
        }
    }
}
