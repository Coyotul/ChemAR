using System;
using System.Collections.Generic;
using ChemAR.Core;
using ChemAR.Perception;
using UnityEngine;
using Vuforia;

namespace ChemAR.VuforiaAdapter
{
    public class VuforiaPerceptionAdapter : MonoBehaviour, ITrackedMarkerSource
    {
        public event Action<TrackedMarkerPose> OnMarkerAdded;
        public event Action<TrackedMarkerPose> OnMarkerUpdated;
        public event Action<string> OnMarkerLost;

        public bool IsSourceActive => isActiveAndEnabled;

        private readonly Dictionary<string, TrackedMarkerPose> activeMarkers = new();
        public IReadOnlyDictionary<string, TrackedMarkerPose> ActiveMarkers => activeMarkers;

        private readonly List<VuforiaTrackedCard> trackedCards = new();

        private void OnEnable()
        {
            ChemAR.UI.ChemARUIManager.OnRequestRevertAll += ClearAllMemory;
        }

        private void OnDisable()
        {
            ChemAR.UI.ChemARUIManager.OnRequestRevertAll -= ClearAllMemory;
        }

        private void Start()
        {
            RegisterExistingCards();
            AttachToPerceptionManager();
        }

        public void RegisterExistingCards()
        {
            foreach (var card in trackedCards)
            {
                if (card != null) card.OnTrackingChanged -= HandleCardTrackingChanged;
            }
            trackedCards.Clear();
            trackedCards.AddRange(FindObjectsByType<VuforiaTrackedCard>(FindObjectsSortMode.None));

            foreach (var card in trackedCards)
            {
                card.OnTrackingChanged += HandleCardTrackingChanged;
                if (card.IsTracked)
                {
                    HandleCardTrackingChanged(card, true);
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var card in trackedCards)
            {
                if (card != null) card.OnTrackingChanged -= HandleCardTrackingChanged;
            }
        }

        private void AttachToPerceptionManager()
        {
            if (ARPerceptionManager.Instance != null)
            {
                ARPerceptionManager.Instance.SetExternalARSource(this);
            }
        }

        public void ClearAllMemory()
        {
            var ids = new List<string>(activeMarkers.Keys);
            activeMarkers.Clear();
            foreach (var id in ids)
            {
                OnMarkerLost?.Invoke(id);
            }
        }

        private string GetCardId(VuforiaTrackedCard card)
        {
            var obs = card.GetComponent<ObserverBehaviour>();
            if (obs != null && !string.IsNullOrEmpty(obs.TargetName))
            {
                return obs.TargetName;
            }
            return card.gameObject.name;
        }

        private void HandleCardTrackingChanged(VuforiaTrackedCard card, bool isConfirmedTracked)
        {
            if (card == null) return;
            string id = GetCardId(card);

            if (isConfirmedTracked)
            {
                bool isNew = !activeMarkers.TryGetValue(id, out var pose);
                if (isNew)
                {
                    pose = new TrackedMarkerPose(id, card.Symbol);
                    activeMarkers[id] = pose;
                }

                var quality = card.IsDirectTracked ? MarkerTrackingQuality.HighQuality : MarkerTrackingQuality.Good;
                pose.UpdatePose(card.SmoothedPosition, card.SmoothedRotation, quality, 1.0f);

                if (isNew) OnMarkerAdded?.Invoke(pose);
                else OnMarkerUpdated?.Invoke(pose);
            }
            else
            {
                if (activeMarkers.Remove(id, out var pose))
                {
                    pose.SetTrackingState(false, MarkerTrackingQuality.NotTracked, 0f);
                    OnMarkerLost?.Invoke(id);
                }
            }
        }

        private void LateUpdate()
        {
            for (int i = 0; i < trackedCards.Count; i++)
            {
                var card = trackedCards[i];
                if (card == null || !card.IsTracked) continue;

                string id = GetCardId(card);
                if (activeMarkers.TryGetValue(id, out var pose))
                {
                    Vector3 pos = card.SmoothedPosition;
                    Quaternion rot = card.SmoothedRotation;
                    if (Vector3.Distance(pose.Position, pos) > 0.001f ||
                        Quaternion.Angle(pose.Rotation, rot) > 0.5f)
                    {
                        var quality = card.IsDirectTracked ? MarkerTrackingQuality.HighQuality : MarkerTrackingQuality.Good;
                        pose.UpdatePose(pos, rot, quality, 1.0f);
                        OnMarkerUpdated?.Invoke(pose);
                    }
                }
            }
        }
    }
}
