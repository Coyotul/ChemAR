using System;
using System.Collections;
using System.Collections.Generic;
using ChemAR.Chemistry;
using ChemAR.Core;
using ChemAR.Render;
using ChemAR.UI;
using UnityEngine;
using Vuforia;

namespace ChemAR.VuforiaAdapter
{
    [RequireComponent(typeof(ObserverBehaviour))]
    public class VuforiaTrackedCard : MonoBehaviour
    {
        private static readonly List<VuforiaTrackedCard> activeCardsRegistry = new();
        public static IReadOnlyList<VuforiaTrackedCard> AllCards => activeCardsRegistry;

        [Header("Element Definition")]
        [SerializeField] private string elementSymbol = "H";
        [SerializeField] private float cardWidth = 0.12f;

        [Header("Visualization")]
        [SerializeField] private AtomVisualizer childAtomVisualizer;
        [SerializeField] private bool autoCreateVisualizerIfMissing = true;

        [Header("Stability Guards")]
        [Tooltip("Time in seconds the marker must be continuously detected directly before confirming")]
        [SerializeField] private float trackingConfirmationTime = 0.20f;

        [Tooltip("Time in seconds the marker must be continuously lost before declaring lost")]
        [SerializeField] private float trackingLostDebounceTime = 0.45f;

        [Tooltip("Minimum distance in meters from another active card to prevent ghost overlap detections")]
        [SerializeField] private float minSpatialSeparation = 0.115f;

        [Tooltip("Max time to sustain EXTENDED_TRACKED without direct optical TRACKED confirmation")]
        [SerializeField] private float maxExtendedTrackingSeconds = 1.5f;

        [Header("Motion & Stillness Thresholds")]
        [SerializeField] private float stationaryLinearSpeedThreshold = 0.085f; // 8.5 cm/s (tolerant to handheld phone tremor)
        [SerializeField] private float stationaryAngularSpeedThreshold = 55f; // deg/s

        [Header("Optical Verification")]
        [Tooltip("Validate that the observed color family matches the expected element card")]
        [SerializeField] private bool enableOpticalColorVerification = true;

        private ObserverBehaviour observer;
        private bool isTracked;
        private bool isReacting;
        private float confirmedTrackedStartTime;
        private float lastTrackedTime;
        private float lastDirectTrackedTime;

        // Raw tracking state from Vuforia observer events
        private bool rawTracked;
        private float rawTrackedStartTime;
        private float rawLostStartTime;

        // Optical verification state
        private bool isColorVerified;
        private bool opticalMatchConfirmedExact;
        private bool opticalContradictionDetected;
        private Coroutine opticalSamplingCoroutine;
        private Texture2D sampleTexture;

        // Adaptive EMA smoothing & velocity state
        private bool hasSmoothedPose;
        private Vector3 smoothedWorldPos;
        private Quaternion smoothedWorldRot;
        private Vector3 prevFrameRawPos;
        private Quaternion prevFrameRawRot;
        private bool hasPrevFramePose;
        private float stationaryDuration;

        public string Symbol => elementSymbol;
        public float Width => cardWidth;
        public bool IsTracked => isTracked;
        public bool IsReacting => isReacting;
        public bool IsDirectTracked => observer != null && observer.TargetStatus.Status == Status.TRACKED;
        public float LastTrackedTime => lastTrackedTime;
        public float ConfirmedTrackedDuration => isTracked ? (Time.time - confirmedTrackedStartTime) : 0f;
        public float RawTrackedDuration => rawTracked ? (Time.time - rawTrackedStartTime) : 0f;
        public float CurrentLinearSpeed { get; private set; }
        public float CurrentAngularSpeed { get; private set; }
        public float StationaryDuration => stationaryDuration;
        public bool IsStationary => isTracked && CurrentLinearSpeed <= stationaryLinearSpeedThreshold && CurrentAngularSpeed <= stationaryAngularSpeedThreshold;
        public Vector3 SmoothedPosition => hasSmoothedPose ? smoothedWorldPos : transform.position;
        public Quaternion SmoothedRotation => hasSmoothedPose ? smoothedWorldRot : transform.rotation;
        public AtomVisualizer AtomVisualizer => childAtomVisualizer;

        public event Action<VuforiaTrackedCard, bool> OnTrackingChanged;

        private void OnEnable()
        {
            if (!activeCardsRegistry.Contains(this))
            {
                activeCardsRegistry.Add(this);
            }
            ChemARUIManager.OnRequestRevertAll += ForceReset;
        }

        private void OnDisable()
        {
            activeCardsRegistry.Remove(this);
            ChemARUIManager.OnRequestRevertAll -= ForceReset;
            if (opticalSamplingCoroutine != null)
            {
                StopCoroutine(opticalSamplingCoroutine);
                opticalSamplingCoroutine = null;
            }
        }

        private void Awake()
        {
            observer = GetComponent<ObserverBehaviour>();
            if (string.IsNullOrEmpty(elementSymbol))
            {
                elementSymbol = ParseSymbolFromName(gameObject.name);
            }

            // Cleanup any orphaned roots named "VisualRoot" left at scene root level
            var roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == "VisualRoot")
                {
                    Destroy(roots[i]);
                }
            }

            SetupVisualizer();
        }

        private void Start()
        {
            if (observer != null)
            {
                observer.OnTargetStatusChanged += HandleTargetStatusChanged;
                HandleTargetStatusChanged(observer, observer.TargetStatus);
            }

            SetupVisualizer();
        }

        private void OnDestroy()
        {
            activeCardsRegistry.Remove(this);
            if (observer != null)
            {
                observer.OnTargetStatusChanged -= HandleTargetStatusChanged;
            }
            if (sampleTexture != null)
            {
                Destroy(sampleTexture);
                sampleTexture = null;
            }
        }

        public void ConfigureElement(string symbol, float width = 0.12f)
        {
            this.elementSymbol = symbol;
            this.cardWidth = width;
            SetupVisualizer();
        }

        private void SetupVisualizer()
        {
            if (childAtomVisualizer != null && childAtomVisualizer.transform.parent != transform)
            {
                childAtomVisualizer.transform.SetParent(transform, false);
                childAtomVisualizer.transform.localPosition = Vector3.zero;
                childAtomVisualizer.transform.localRotation = Quaternion.identity;
            }

            if (childAtomVisualizer == null)
            {
                childAtomVisualizer = GetComponentInChildren<AtomVisualizer>(true);
            }

            var el = ChemistryDatabase.Instance.GetElement(elementSymbol);
            if (el != null)
            {
                if (childAtomVisualizer == null && autoCreateVisualizerIfMissing)
                {
                    var visGo = new GameObject($"Atom_{elementSymbol}");
                    visGo.transform.SetParent(transform, false);
                    visGo.transform.localPosition = Vector3.zero;
                    visGo.transform.localRotation = Quaternion.identity;
                    childAtomVisualizer = visGo.AddComponent<AtomVisualizer>();
                }

                if (childAtomVisualizer != null && childAtomVisualizer.Element == null)
                {
                    childAtomVisualizer.Initialize(el);
                }
            }

            if (childAtomVisualizer != null)
            {
                childAtomVisualizer.transform.localPosition = Vector3.zero;
                childAtomVisualizer.transform.localRotation = Quaternion.identity;
                childAtomVisualizer.gameObject.SetActive(isTracked);
            }
        }

        /// <summary>
        /// Validates that the card is physically visible within the active camera's frustum
        /// and facing towards the camera (preventing extended tracking hallucinations and out-of-screen ghosts).
        /// </summary>
        public bool IsVisibleInCamera()
        {
            var cam = Camera.main;
            if (cam == null) return true;

            Vector3 cardPos = transform.position;
            Vector3 vp = cam.WorldToViewportPoint(cardPos);

            if (vp.z < 0.04f || vp.z > 3.5f) return false;
            if (vp.x < -0.08f || vp.x > 1.08f || vp.y < -0.08f || vp.y > 1.08f) return false;

            Vector3 toCam = (cam.transform.position - cardPos).normalized;
            if (Vector3.Dot(transform.up, toCam) < -0.10f) return false;

            return true;
        }

        private void HandleTargetStatusChanged(ObserverBehaviour obs, TargetStatus status)
        {
            // Debounce and optical/spatial checks in Update() manage transitions cleanly.
        }

        private void Update()
        {
            bool inCam = IsVisibleInCamera();
            var status = observer != null ? observer.TargetStatus.Status : Status.NO_POSE;
            bool directTracked = status == Status.TRACKED;
            bool extendedTracked = status == Status.EXTENDED_TRACKED;

            if (directTracked && inCam)
            {
                lastDirectTrackedTime = Time.time;
            }

            // Require direct optical TRACKED to initially acquire a card; allow EXTENDED_TRACKED only to sustain an already-tracked card briefly
            bool obsValidForState = rawTracked
                ? (directTracked || (extendedTracked && (Time.time - lastDirectTrackedTime <= maxExtendedTrackingSeconds)))
                : directTracked;

            bool actuallyValid = inCam && obsValidForState;

            if (!actuallyValid)
            {
                CurrentLinearSpeed = 0f;
                CurrentAngularSpeed = 0f;
                stationaryDuration = 0f;
                hasPrevFramePose = false;

                if (rawLostStartTime == 0f)
                {
                    rawLostStartTime = Time.time;
                }

                if (Time.time - rawLostStartTime >= trackingLostDebounceTime)
                {
                    if (isTracked)
                    {
                        SetTrackedConfirmed(false);
                    }
                    ResetRawTrackingState();
                }
                return;
            }

            rawLostStartTime = 0f;
            UpdateMotionMetrics();

            if (!rawTracked)
            {
                rawTracked = true;
                rawTrackedStartTime = Time.time;
                opticalMatchConfirmedExact = false;
                opticalContradictionDetected = false;
                isColorVerified = !enableOpticalColorVerification;

                if (enableOpticalColorVerification && gameObject.activeInHierarchy)
                {
                    if (opticalSamplingCoroutine != null) StopCoroutine(opticalSamplingCoroutine);
                    opticalSamplingCoroutine = StartCoroutine(OpticalVerificationRoutine());
                }
            }

            // Confirm card once debounce, optical check, and spatial mutex all pass
            if (!isTracked && rawTracked)
            {
                if (Time.time - rawTrackedStartTime >= trackingConfirmationTime)
                {
                    if (isColorVerified && !opticalContradictionDetected && !IsPositionOccupiedOrDisputed())
                    {
                        SetTrackedConfirmed(true);
                    }
                }
            }
            else if (isTracked && rawTracked)
            {
                lastTrackedTime = Time.time;
                CheckAndResolveSpatialConflict();
            }
        }

        private void UpdateMotionMetrics()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            // Update smoothed pose first so velocity checks ignore 1-frame raw Vuforia micro-jitter
            Vector3 targetPos = transform.position;
            Quaternion targetRot = transform.rotation;

            if (!hasSmoothedPose)
            {
                smoothedWorldPos = targetPos;
                smoothedWorldRot = targetRot;
                hasSmoothedPose = true;
            }
            else
            {
                float speedFactor = Mathf.Clamp01(CurrentLinearSpeed / 0.35f);
                float posRate = Mathf.Lerp(10f, 32f, speedFactor);
                float rotRate = Mathf.Lerp(10f, 28f, speedFactor);

                float posAlpha = 1f - Mathf.Exp(-posRate * dt);
                float rotAlpha = 1f - Mathf.Exp(-rotRate * dt);

                smoothedWorldPos = Vector3.Lerp(smoothedWorldPos, targetPos, posAlpha);
                smoothedWorldRot = Quaternion.Slerp(smoothedWorldRot, targetRot, rotAlpha);
            }

            if (!hasPrevFramePose)
            {
                prevFrameRawPos = smoothedWorldPos;
                prevFrameRawRot = smoothedWorldRot;
                hasPrevFramePose = true;
                CurrentLinearSpeed = 0f;
                CurrentAngularSpeed = 0f;
                return;
            }

            float instLinear = Vector3.Distance(smoothedWorldPos, prevFrameRawPos) / dt;
            float instAngular = Quaternion.Angle(smoothedWorldRot, prevFrameRawRot) / dt;

            float ema = 1f - Mathf.Exp(-8f * dt);
            CurrentLinearSpeed = Mathf.Lerp(CurrentLinearSpeed, instLinear, ema);
            CurrentAngularSpeed = Mathf.Lerp(CurrentAngularSpeed, instAngular, ema);

            prevFrameRawPos = smoothedWorldPos;
            prevFrameRawRot = smoothedWorldRot;

            if (isTracked && CurrentLinearSpeed <= stationaryLinearSpeedThreshold && CurrentAngularSpeed <= stationaryAngularSpeedThreshold)
            {
                stationaryDuration += dt;
            }
            else
            {
                stationaryDuration = 0f;
            }
        }

        private void LateUpdate()
        {
            if (!isTracked || childAtomVisualizer == null || !childAtomVisualizer.gameObject.activeSelf)
            {
                return;
            }

            childAtomVisualizer.transform.SetPositionAndRotation(SmoothedPosition, SmoothedRotation);
        }

        private bool IsPositionOccupiedOrDisputed()
        {
            for (int i = 0; i < activeCardsRegistry.Count; i++)
            {
                var other = activeCardsRegistry[i];
                if (other == null || other == this) continue;

                float dist = Vector3.Distance(transform.position, other.transform.position);
                if (dist < minSpatialSeparation)
                {
                    if (other.IsTracked)
                    {
                        return true;
                    }

                    if (other.rawTracked)
                    {
                        if (other.opticalMatchConfirmedExact && !this.opticalMatchConfirmedExact)
                        {
                            return true;
                        }
                        if (other.RawTrackedDuration > this.RawTrackedDuration + 0.05f)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private void CheckAndResolveSpatialConflict()
        {
            for (int i = 0; i < activeCardsRegistry.Count; i++)
            {
                var other = activeCardsRegistry[i];
                if (other == null || other == this || !other.IsTracked) continue;

                float dist = Vector3.Distance(transform.position, other.transform.position);
                if (dist < minSpatialSeparation)
                {
                    bool otherWins = false;

                    if (other.opticalMatchConfirmedExact && !this.opticalMatchConfirmedExact)
                    {
                        otherWins = true;
                    }
                    else if (!other.opticalMatchConfirmedExact && this.opticalMatchConfirmedExact)
                    {
                        otherWins = false;
                    }
                    else if (other.isColorVerified && !this.isColorVerified)
                    {
                        otherWins = true;
                    }
                    else if (!other.isColorVerified && this.isColorVerified)
                    {
                        otherWins = false;
                    }
                    else if (other.ConfirmedTrackedDuration > this.ConfirmedTrackedDuration + 0.10f)
                    {
                        otherWins = true;
                    }
                    else if (Mathf.Abs(other.ConfirmedTrackedDuration - this.ConfirmedTrackedDuration) <= 0.10f)
                    {
                        bool thisDirect = IsDirectTracked;
                        bool otherDirect = other.IsDirectTracked;
                        if (!thisDirect && otherDirect)
                        {
                            otherWins = true;
                        }
                        else
                        {
                            otherWins = other.RawTrackedDuration > this.RawTrackedDuration;
                        }
                    }

                    if (otherWins)
                    {
                        Debug.LogWarning($"<color=#ffab00>[ChemAR] Conflict rezolvat: {elementSymbol} suprimat în favoarea {other.Symbol} (distanță {dist:F3}m < {minSpatialSeparation:F2}m)</color>");
                        SetTrackedConfirmed(false);
                        ResetRawTrackingState();
                        return;
                    }
                }
            }
        }

        private void ResetRawTrackingState()
        {
            rawTracked = false;
            rawTrackedStartTime = 0f;
            isColorVerified = false;
            opticalMatchConfirmedExact = false;
            opticalContradictionDetected = false;
            hasSmoothedPose = false;
            hasPrevFramePose = false;
            stationaryDuration = 0f;
            if (opticalSamplingCoroutine != null)
            {
                StopCoroutine(opticalSamplingCoroutine);
                opticalSamplingCoroutine = null;
            }
        }

        private void SetTrackedConfirmed(bool tracked)
        {
            if (isTracked == tracked) return;

            isTracked = tracked;
            if (isTracked)
            {
                confirmedTrackedStartTime = Time.time;
                lastTrackedTime = Time.time;
                hasSmoothedPose = false;
                Debug.Log($"<color=#00e676><b>[ChemAR] Marker CONFIRMAT: {elementSymbol}</b></color>");
            }
            else
            {
                hasSmoothedPose = false;
                stationaryDuration = 0f;
                Debug.Log($"<color=#ff9100><b>[ChemAR] Marker PIERDUT: {elementSymbol}</b></color>");
            }

            UpdateVisualState();
            OnTrackingChanged?.Invoke(this, isTracked);

            var ui = ChemARUIManager.Instance;
            if (ui != null)
            {
                ui.NotifyMarkerTrackingChanged(isTracked);
            }
        }

        public void ForceReset()
        {
            isReacting = false;
            rawLostStartTime = 0f;
            ResetRawTrackingState();
            SetTrackedConfirmed(false);
            UpdateVisualState();
        }

        public void SetReacting(bool reacting)
        {
            isReacting = reacting;
            UpdateVisualState();
        }

        private void UpdateVisualState()
        {
            if (childAtomVisualizer == null)
            {
                SetupVisualizer();
            }
            if (childAtomVisualizer == null) return;

            if (!isTracked)
            {
                childAtomVisualizer.gameObject.SetActive(false);
            }
            else
            {
                if (!hasSmoothedPose)
                {
                    childAtomVisualizer.transform.localPosition = Vector3.zero;
                    childAtomVisualizer.transform.localRotation = Quaternion.identity;
                }
                childAtomVisualizer.gameObject.SetActive(true);
                childAtomVisualizer.transform.localScale = Vector3.one * ChemARUIManager.CurrentScale;
                childAtomVisualizer.SetReactingState(isReacting);
            }
        }

        /// <summary>
        /// Lightweight optical color verification tailored to the redesigned cards.
        /// Samples colored banner/accent zones in local X-Z space to guard against gross misidentifications
        /// while remaining tolerant of warm/cool room lighting.
        /// </summary>
        private IEnumerator OpticalVerificationRoutine()
        {
            int checks = 0;
            Vector3[] samplePointsLocal =
            {
                new Vector3(-cardWidth * 0.18f, 0f, cardWidth * 0.39f),  // Top banner left
                new Vector3( cardWidth * 0.18f, 0f, cardWidth * 0.39f),  // Top banner right
                new Vector3(-cardWidth * 0.18f, 0f, -cardWidth * 0.39f), // Bottom banner left
                new Vector3( cardWidth * 0.18f, 0f, -cardWidth * 0.39f), // Bottom banner right
                new Vector3(-cardWidth * 0.41f, 0f, 0f),                 // Left accent zone
                new Vector3( cardWidth * 0.41f, 0f, 0f)                  // Right accent zone
            };

            while (rawTracked && !isTracked && checks < 5)
            {
                yield return new WaitForEndOfFrame();
                checks++;

                if (!rawTracked || isTracked) yield break;

                var cam = Camera.main;
                if (cam == null)
                {
                    isColorVerified = true;
                    yield break;
                }

                if (sampleTexture == null)
                {
                    sampleTexture = new Texture2D(1, 1, TextureFormat.RGB24, false);
                }

                int redVotes = 0, orangeVotes = 0, yellowVotes = 0, greenVotes = 0, tealVotes = 0, cyanVotes = 0, deepBlueVotes = 0, purpleVotes = 0, magentaVotes = 0, neutralDarkVotes = 0;
                int validSamples = 0;

                for (int i = 0; i < samplePointsLocal.Length; i++)
                {
                    Vector3 worldPos = transform.TransformPoint(samplePointsLocal[i]);
                    Vector3 screenPos = cam.WorldToScreenPoint(worldPos);

                    if (screenPos.z > 0.05f &&
                        screenPos.x >= 2 && screenPos.x < Screen.width - 2 &&
                        screenPos.y >= 2 && screenPos.y < Screen.height - 2)
                    {
                        try
                        {
                            sampleTexture.ReadPixels(new Rect((int)screenPos.x, (int)screenPos.y, 1, 1), 0, 0);
                            Color c = sampleTexture.GetPixel(0, 0);

                            float r = c.r, g = c.g, b = c.b;
                            float maxVal = Mathf.Max(r, Mathf.Max(g, b));
                            float minVal = Mathf.Min(r, Mathf.Min(g, b));
                            float sat = (maxVal > 0.001f) ? (maxVal - minVal) / maxVal : 0f;

                            // Skip bright white paper / glare and pure black ink
                            if (r > 0.88f && g > 0.88f && b > 0.88f) continue;
                            if (maxVal < 0.06f) continue;

                            validSamples++;

                            if (maxVal < 0.45f && sat < 0.22f)
                            {
                                neutralDarkVotes++;
                            }

                            if (sat >= 0.20f)
                            {
                                float sum = r + g + b + 0.001f;
                                float nr = r / sum;
                                float ng = g / sum;
                                float nb = b / sum;

                                if (nr > 0.35f && ng > 0.30f && nb < 0.20f) yellowVotes++;
                                else if (nr > 0.44f && ng >= 0.19f && ng <= 0.32f && nb < 0.18f) orangeVotes++;
                                else if (nr > 0.44f && nr > ng * 1.25f && nr > nb * 1.25f) redVotes++;
                                else if (nr > 0.36f && nb > 0.24f && ng < 0.24f) magentaVotes++;
                                else if (ng > 0.39f && ng > nr * 1.18f && ng > nb * 1.15f) greenVotes++;
                                else if (ng > 0.33f && nb > 0.31f && nr < 0.23f && ng >= nb * 0.90f) tealVotes++;
                                else if (nr > 0.27f && nb > 0.34f && ng < 0.28f) purpleVotes++;
                                else if (nb > 0.34f && ng > 0.26f && nr < 0.24f) cyanVotes++;
                                else if (nb > 0.42f && ng < 0.30f && nr < 0.24f) deepBlueVotes++;
                            }
                        }
                        catch
                        {
                            // Platform does not allow ReadPixels (fail-open)
                            isColorVerified = true;
                            yield break;
                        }
                    }
                }

                if (validSamples > 0)
                {
                    bool exactMatch = false;
                    bool contradiction = false;

                    switch (elementSymbol)
                    {
                        case "O":
                            exactMatch = redVotes > 0 && greenVotes == 0 && deepBlueVotes == 0 && cyanVotes == 0;
                            contradiction = (greenVotes + deepBlueVotes + cyanVotes + purpleVotes + yellowVotes) >= 2 && (redVotes + orangeVotes) == 0;
                            break;
                        case "Fe":
                            exactMatch = (orangeVotes + redVotes) > 0 && greenVotes == 0 && deepBlueVotes == 0 && cyanVotes == 0;
                            contradiction = (greenVotes + deepBlueVotes + cyanVotes + purpleVotes) >= 2 && (orangeVotes + redVotes + yellowVotes) == 0;
                            break;
                        case "S":
                            exactMatch = yellowVotes > 0 && greenVotes == 0 && deepBlueVotes == 0 && purpleVotes == 0;
                            contradiction = (deepBlueVotes + cyanVotes + purpleVotes) >= 2 && (yellowVotes + orangeVotes) == 0;
                            break;
                        case "Ca":
                            exactMatch = (magentaVotes + redVotes + purpleVotes) > 0 && greenVotes == 0 && yellowVotes == 0;
                            contradiction = (greenVotes + yellowVotes + cyanVotes + deepBlueVotes) >= 2 && (magentaVotes + redVotes + purpleVotes) == 0;
                            break;
                        case "Mg":
                            exactMatch = (tealVotes + greenVotes + cyanVotes) > 0 && redVotes == 0 && yellowVotes == 0 && purpleVotes == 0;
                            contradiction = (redVotes + orangeVotes + yellowVotes + purpleVotes) >= 2 && (tealVotes + greenVotes + cyanVotes) == 0;
                            break;
                        case "Cl":
                            exactMatch = greenVotes > 0 && redVotes == 0 && purpleVotes == 0;
                            contradiction = (redVotes + orangeVotes + purpleVotes + deepBlueVotes) >= 2 && (greenVotes + tealVotes) == 0;
                            break;
                        case "Na":
                            exactMatch = purpleVotes > 0 && greenVotes == 0 && redVotes == 0;
                            contradiction = (greenVotes + yellowVotes) >= 2 && (purpleVotes + magentaVotes) == 0;
                            break;
                        case "H":
                            exactMatch = cyanVotes > 0 && redVotes == 0 && greenVotes == 0 && purpleVotes == 0;
                            if (!exactMatch && (deepBlueVotes + tealVotes) > 0 && redVotes == 0 && greenVotes == 0 && purpleVotes == 0 && !IsPositionOccupiedOrDisputed())
                            {
                                isColorVerified = true;
                            }
                            contradiction = (redVotes + orangeVotes + yellowVotes + greenVotes + purpleVotes) >= 2 && (cyanVotes + deepBlueVotes + tealVotes) == 0;
                            break;
                        case "N":
                            exactMatch = deepBlueVotes > 0 && redVotes == 0 && greenVotes == 0 && purpleVotes == 0;
                            if (!exactMatch && cyanVotes > 0 && redVotes == 0 && greenVotes == 0 && purpleVotes == 0 && !IsPositionOccupiedOrDisputed())
                            {
                                isColorVerified = true;
                            }
                            contradiction = (redVotes + orangeVotes + yellowVotes + greenVotes + purpleVotes) >= 2 && (deepBlueVotes + cyanVotes) == 0;
                            break;
                        case "C":
                            int vividTotal = redVotes + orangeVotes + yellowVotes + greenVotes + tealVotes + purpleVotes + magentaVotes + cyanVotes + deepBlueVotes;
                            exactMatch = neutralDarkVotes > 0 && vividTotal == 0;
                            contradiction = vividTotal >= 2;
                            break;
                        default:
                            exactMatch = true;
                            break;
                    }

                    opticalContradictionDetected = contradiction;
                    if (exactMatch)
                    {
                        opticalMatchConfirmedExact = true;
                        isColorVerified = true;
                        yield break;
                    }
                    if (isColorVerified)
                    {
                        yield break;
                    }
                }

                yield return new WaitForSeconds(0.08f);
            }

            // If no usable chromatic samples could be read (e.g., camera feed unavailable in Editor PlayMode)
            // and no contradiction was observed, allow confirmation only if no other card is contesting this spot.
            if (!isColorVerified && !opticalContradictionDetected && !IsPositionOccupiedOrDisputed())
            {
                isColorVerified = true;
            }
        }

        public static string ParseSymbolFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "H";
            string upper = name.ToUpperInvariant();
            if (upper.Contains("NACL")) return "NaCl";
            if (upper.Contains("NA")) return "Na";
            if (upper.Contains("CL")) return "Cl";
            if (upper.Contains("FE")) return "Fe";
            if (upper.Contains("CA")) return "Ca";
            if (upper.Contains("MG")) return "Mg";
            if (upper.Contains("CO2")) return "CO2";
            if (upper.Contains("H2O")) return "H2O";
            if (upper.Contains("NH3")) return "NH3";
            if (upper.Contains("NO2")) return "NO2";
            if (upper.Contains("SO2")) return "SO2";
            if (upper.EndsWith("_H") || upper.Contains("HIDROGEN") || upper.Contains("HYDROGEN")) return "H";
            if (upper.EndsWith("_O") || upper.Contains("OXIGEN") || upper.Contains("OXYGEN")) return "O";
            if (upper.EndsWith("_C") || upper.Contains("CARBON")) return "C";
            if (upper.EndsWith("_N") || upper.Contains("AZOT") || upper.Contains("NITROGEN")) return "N";
            if (upper.EndsWith("_S") || upper.Contains("SULF") || upper.Contains("SULFUR")) return "S";

            int underscore = name.LastIndexOf('_');
            if (underscore >= 0 && underscore < name.Length - 1)
            {
                return name.Substring(underscore + 1).Trim();
            }
            return name.Trim();
        }
    }
}
