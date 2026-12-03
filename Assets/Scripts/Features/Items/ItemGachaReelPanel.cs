using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// World-space slot reel above an item box. A fixed pool of cells scrolls right to left with an ease-out and
    /// always stops with the host-decided result centred. Cells passing by are local decoration; only the cell at
    /// the stop index is forced to the result. Shortly after the stop the strip (backdrop and other cells) fades out,
    /// leaving only the emphasised result. Purely local presentation: the box never depends on its details.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemGachaReelPanel : MonoBehaviour, IItemGachaPanel
    {
        private const int PoolMargin = 2;

        [Header("References")]
        [SerializeField] private ItemCatalog catalog;
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform cellTemplate;
        [SerializeField] private Image frame;

        [Header("Layout (canvas pixels)")]
        [SerializeField, Range(3, 7)] private int visibleCells = 5;
        [SerializeField, Min(8f)] private float cellSize = 100f;
        [SerializeField, Min(0f)] private float cellSpacing = 10f;
        [SerializeField, Min(0f)] private float framePadding = 8f;

        [Header("Spin")]
        [Tooltip("Reel duration. Default ends exactly when the host flips the box to Ready (ItemBoxTiming).")]
        [SerializeField, Min(0.2f)] private float spinSeconds = ItemBoxTiming.ReelSeconds;
        [Tooltip("Cells the reel travels before stopping; more cells means a faster start.")]
        [SerializeField, Min(8)] private int travelCells = 28;
        [Tooltip("0..1 progress curve. Default is a cubic ease-out: fast start, slow stop.")]
        [SerializeField] private AnimationCurve spinCurve = new(new Keyframe(0f, 0f, 0f, 3f), new Keyframe(1f, 1f, 0f, 0f));

        [Header("Result emphasis")]
        [SerializeField, Min(1f)] private float resultScale = 1.3f;
        [SerializeField, Min(0.01f)] private float resultPunchSeconds = 0.2f;
        [SerializeField] private Color frameColor = new(1f, 1f, 1f, 0.9f);
        [SerializeField] private Color resultFrameColor = new(1f, 0.82f, 0.15f, 1f);

        [Header("Strip fade after stop")]
        [Tooltip("Time after the stop before the backdrop and the other cells start fading out.")]
        [SerializeField, Min(0f)] private float stripHideDelaySeconds = 0.2f;
        [Tooltip("Fade-out time of the backdrop and the other cells.")]
        [SerializeField, Min(0f)] private float stripFadeSeconds = 0.25f;

        [Header("Facing")]
        [SerializeField] private bool billboard = true;
        [SerializeField] private Vector3 fixedEuler = new(58f, 0f, 0f);

        private readonly List<RectTransform> cells = new();
        private readonly List<Image> icons = new();
        private readonly List<CanvasGroup> cellGroups = new();
        private readonly List<Sprite> pickable = new();
        private Camera lookCamera;
        private Image backdrop;
        private RectMask2D mask;
        private int stopIndex;
        private uint salt;
        private ItemKind result;
        private float elapsed;
        private float resultAge;
        private bool spinning;
        private bool showingResult;

        public event Action<ItemKind> Finished;

        public bool IsSpinning => spinning;
        public bool ShowsResult => showingResult;
        public ItemKind Result => result;
        public int StopIndex => stopIndex;
        public float ScrollPosition { get; private set; }

        /// <summary>True when the reel has stopped with the cell centred and showing the item for <paramref name="kind"/>.</summary>
        public bool IsStoppedOn(ItemKind kind) =>
            showingResult && result == kind && Mathf.Approximately(ScrollPosition, stopIndex) &&
            catalog != null && catalog.TryGetSprite(kind, out var expected) && SpriteAt(Mathf.RoundToInt(ScrollPosition)) == expected &&
            Mathf.Abs(cells[((stopIndex % cells.Count) + cells.Count) % cells.Count].anchoredPosition.x) < 0.001f;

        private void Awake() => Build();

        private void OnEnable() => SetStripAlpha(1f);

        private void OnDisable()
        {
            spinning = false;
            showingResult = false;
        }

        public void LetGacha(ItemKind result)
        {
            Build();
            this.result = result;
            CollectSprites();
            salt = (uint)UnityEngine.Random.Range(1, int.MaxValue);
            stopIndex = Mathf.Max(travelCells, visibleCells);
            elapsed = 0f;
            resultAge = 0f;
            showingResult = false;
            spinning = true;
            if (frame != null)
                frame.color = frameColor;
            Scroll(0f);
            Face();
        }

        private void Update()
        {
            if (spinning)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / spinSeconds);
                if (progress >= 1f)
                    Stop();
                else
                    Scroll(Mathf.Clamp01(spinCurve.Evaluate(progress)) * stopIndex); // never overshoots the stop cell
            }
            else if (showingResult)
            {
                resultAge += Time.deltaTime;
                Scroll(stopIndex);
            }
        }

        private void LateUpdate() => Face();

        private void Stop()
        {
            spinning = false;
            showingResult = true;
            resultAge = 0f;
            Scroll(stopIndex);
            if (frame != null)
                frame.color = resultFrameColor;
            Finished?.Invoke(result);
        }

        private void Face()
        {
            if (!billboard)
            {
                transform.localRotation = Quaternion.Euler(fixedEuler);
                return;
            }

            if (lookCamera == null || !lookCamera.isActiveAndEnabled)
                lookCamera = Camera.main;
            if (lookCamera != null)
                transform.rotation = lookCamera.transform.rotation;
            else
                transform.localRotation = Quaternion.Euler(fixedEuler);
        }

        // Cell i sits at (i - position) * pitch; slot = i mod pool recycles the fixed set of cells.
        private void Scroll(float position)
        {
            ScrollPosition = position;
            float stripAlpha = StripAlpha();
            SetStripAlpha(stripAlpha);
            float pitch = cellSize + cellSpacing;
            int pool = cells.Count;
            int first = Mathf.FloorToInt(position) - pool / 2;
            for (int index = first; index < first + pool; index++)
            {
                int slot = ((index % pool) + pool) % pool;
                float offset = index - position;
                float scale = 1f + 0.12f * Mathf.Clamp01(1f - Mathf.Abs(offset));
                if (showingResult && index == stopIndex)
                    scale = Mathf.Lerp(1.12f, resultScale, Mathf.Clamp01(resultAge / resultPunchSeconds));
                cells[slot].anchoredPosition = new Vector2(offset * pitch, 0f);
                cells[slot].localScale = Vector3.one * scale;
                cellGroups[slot].alpha = showingResult && index == stopIndex ? 1f : stripAlpha;
                var sprite = SpriteAt(index);
                icons[slot].sprite = sprite;
                icons[slot].enabled = sprite != null;
            }
            // The gold frame grows with the result cell so it stays visible around it.
            if (frame != null)
                frame.rectTransform.localScale = Vector3.one *
                    (showingResult ? Mathf.Lerp(1f, resultScale, Mathf.Clamp01(resultAge / resultPunchSeconds)) : 1f);
        }

        private float StripAlpha()
        {
            if (!showingResult)
                return 1f;
            float fading = resultAge - stripHideDelaySeconds;
            if (stripFadeSeconds <= 0f)
                return fading >= 0f ? 0f : 1f;
            return 1f - Mathf.Clamp01(fading / stripFadeSeconds);
        }

        // The backdrop alpha is set on its renderer only, because its children include the result cell.
        private void SetStripAlpha(float alpha)
        {
            if (backdrop != null)
                backdrop.canvasRenderer.SetAlpha(alpha);
            // Once the strip is gone the mask would only clip the enlarged result.
            if (mask != null)
                mask.enabled = alpha > 0f;
        }

        private Sprite SpriteAt(int index)
        {
            if (index == stopIndex)
                return catalog != null && catalog.TryGetSprite(result, out var sprite) ? sprite : null;
            if (pickable.Count == 0)
                return null;
            // Stable per index within one spin, different between spins.
            uint hash = (uint)index * 2654435761u ^ salt;
            hash ^= hash >> 15;
            hash *= 2246822519u;
            hash ^= hash >> 13;
            return pickable[(int)(hash % (uint)pickable.Count)];
        }

        private void CollectSprites()
        {
            pickable.Clear();
            if (catalog == null)
                return;
            for (int index = 0; index < catalog.Count; index++)
            {
                var entry = catalog[index];
                if (entry.kind != ItemKind.None && entry.sprite != null)
                    pickable.Add(entry.sprite);
            }
        }

        private void Build()
        {
            if (cells.Count > 0 || viewport == null || cellTemplate == null)
                return;

            backdrop = viewport.parent.GetComponent<Image>();
            mask = viewport.GetComponent<RectMask2D>();
            float pitch = cellSize + cellSpacing;
            viewport.sizeDelta = new Vector2(visibleCells * pitch - cellSpacing + framePadding * 2f, cellSize + framePadding * 2f);
            if (frame != null)
            {
                var rect = frame.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.one * (cellSize + framePadding);
            }

            int pool = visibleCells + PoolMargin * 2 + 1;
            for (int index = 0; index < pool; index++)
            {
                var cell = Instantiate(cellTemplate, viewport);
                cell.name = "Cell" + index;
                cell.gameObject.SetActive(true);
                cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0.5f, 0.5f);
                cell.sizeDelta = Vector2.one * cellSize;
                cells.Add(cell);
                icons.Add(cell.Find("Icon").GetComponent<Image>());
                cellGroups.Add(cell.gameObject.AddComponent<CanvasGroup>());
            }
            cellTemplate.gameObject.SetActive(false);
        }
    }
}
