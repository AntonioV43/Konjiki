using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ViewportCenterSelector : MonoBehaviour
{
    public enum ScrollAxis { Vertical, Horizontal }

    [Header("References")]
    [Tooltip("Area kotak pemotong tampilan (RectTransform Viewport)")]
    [SerializeField] private RectTransform viewport;
    [Tooltip("Parent dari tombol-tombol menu (memiliki Vertical/Horizontal Layout Group)")]
    [SerializeField] private RectTransform content;

    [Header("Scroll & Auto Padding")]
    [SerializeField] private ScrollAxis axis = ScrollAxis.Vertical;
    [Tooltip("Kecepatan pergeseran tombol menuju tengah viewport")]
    [SerializeField] private float smoothSpeed = 14f;
    [Tooltip("Otomatis atur padding atas/bawah (atau kiri/kanan) sebesar setengah ukuran Viewport")]
    [SerializeField] private bool autoViewportPadding = true;

    [Header("Focus Effect")]
    [Tooltip("Skala tombol yang sedang dipilih di tengah")]
    [SerializeField] private float selectedScale = 1.05f;
    [Tooltip("Skala tombol yang tidak dipilih (mengecil menjauhi tengah)")]
    [SerializeField] private float unselectedScale = 0.78f;
    [Tooltip("Transparansi tombol yang sedang dipilih")]
    [Range(0.1f, 1f)] [SerializeField] private float selectedAlpha = 1f;
    [Tooltip("Transparansi tombol yang tidak dipilih (meredup menjauhi tengah)")]
    [Range(0.05f, 1f)] [SerializeField] private float unselectedAlpha = 0.45f;
    [Tooltip("Jarak jatuh efek mengecil & meredup dari titik tengah (0 = otomatis dari ukuran Viewport)")]
    [SerializeField] private float falloffDistance = 0f;

    [Header("Disappear Effect")]
    [Tooltip("Items farther than this from the center are fully invisible (0 = auto, half the Viewport size)")]
    [SerializeField] private float disappearDistance = 0f;
    [Tooltip("Length of the fade-out zone before reaching Disappear Distance")]
    [SerializeField] private float disappearFadeRange = 100f;

    [Header("Pointer (Mouse) Behavior")]
    [SerializeField] private bool selectOnPointerHover = true;

    private readonly List<ItemVisual> items = new List<ItemVisual>();
    private HorizontalOrVerticalLayoutGroup layoutGroup;
    private bool snapNextFrame = true;
    private Vector2 lastMousePos;
    private float mouseMovedCooldown;

    private class ItemVisual
    {
        public Selectable selectable;
        public RectTransform rect;
        public CanvasGroup canvasGroup;
        public int index;
    }

    private void Awake()
    {
        if (content != null)
            layoutGroup = content.GetComponent<HorizontalOrVerticalLayoutGroup>();
    }

    private void OnEnable()
    {
        snapNextFrame = true;
        CacheItems();
        ApplyAutoPadding();

        if (Mouse.current != null)
            lastMousePos = Mouse.current.position.ReadValue();
    }

    private void CacheItems()
    {
        items.Clear();
        if (content == null) return;

        int idx = 0;
        for (int i = 0; i < content.childCount; i++)
        {
            Transform child = content.GetChild(i);
            if (!child.gameObject.activeSelf) continue;

            if (child.TryGetComponent<Selectable>(out var sel))
            {
                if (!child.TryGetComponent<CanvasGroup>(out var cg))
                    cg = child.gameObject.AddComponent<CanvasGroup>();

                if (selectOnPointerHover)
                {
                    if (!child.TryGetComponent<ViewportHoverSelect>(out var hover))
                        hover = child.gameObject.AddComponent<ViewportHoverSelect>();
                    hover.Init(this);
                }

                items.Add(new ItemVisual
                {
                    selectable = sel,
                    rect = child.GetComponent<RectTransform>(),
                    canvasGroup = cg,
                    index = idx++
                });
            }
        }
    }

    private void ApplyAutoPadding()
    {
        if (!autoViewportPadding || viewport == null || content == null)
            return;

        if (layoutGroup == null)
            layoutGroup = content.GetComponent<HorizontalOrVerticalLayoutGroup>();

        if (layoutGroup == null) return;

        // Pastikan alignment di tengah dan matikan scale-affected layout
        layoutGroup.childAlignment = TextAnchor.MiddleCenter;

        if (axis == ScrollAxis.Vertical)
        {
            int halfHeight = Mathf.RoundToInt(viewport.rect.height * 0.5f);
            layoutGroup.padding.top = halfHeight;
            layoutGroup.padding.bottom = halfHeight;
        }
        else
        {
            int halfWidth = Mathf.RoundToInt(viewport.rect.width * 0.5f);
            layoutGroup.padding.left = halfWidth;
            layoutGroup.padding.right = halfWidth;
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    private void Update()
    {
        // Catat apakah kursor mouse benar-benar digerakkan oleh pemain (mencegah hover berantai saat scroll)
        if (Mouse.current != null)
        {
            Vector2 currentMouse = Mouse.current.position.ReadValue();
            if ((currentMouse - lastMousePos).sqrMagnitude > 2f)
            {
                mouseMovedCooldown = 0.15f;
                lastMousePos = currentMouse;
            }
            else if (mouseMovedCooldown > 0f)
            {
                mouseMovedCooldown -= Time.unscaledDeltaTime;
            }
        }
    }

    private void LateUpdate()
    {
        if (viewport == null || content == null || items.Count == 0)
            return;

        ItemVisual selectedItem = GetCurrentSelectedItem();
        if (selectedItem != null)
        {
            MoveContentToCenterItem(selectedItem, snapNextFrame);
            snapNextFrame = false;
        }

        UpdateVisuals(selectedItem);
    }

    private ItemVisual GetCurrentSelectedItem()
    {
        if (EventSystem.current == null) return null;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current == null) return null;

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].selectable != null && items[i].selectable.gameObject == current)
                return items[i];
        }

        return null;
    }

    private void MoveContentToCenterItem(ItemVisual targetItem, bool instant)
    {
        // Hitung posisi lokal murni dari Layout tanpa terpengaruh localScale tombol
        Vector2 targetPos = content.anchoredPosition;

        if (axis == ScrollAxis.Vertical)
        {
            // Pada Content dengan Pivot (0.5, 0.5), posisi item relatif terhadap tengah Content adalah -localPosition.y
            float desiredY = -targetItem.rect.localPosition.y;
            targetPos.y = desiredY;
        }
        else
        {
            float desiredX = -targetItem.rect.localPosition.x;
            targetPos.x = desiredX;
        }

        if (instant)
        {
            content.anchoredPosition = targetPos;
        }
        else
        {
            content.anchoredPosition = Vector2.Lerp(
                content.anchoredPosition,
                targetPos,
                1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime)
            );
        }
    }
    private void UpdateVisuals(ItemVisual selectedItem)
    {
        float viewportSize = axis == ScrollAxis.Vertical ? viewport.rect.height : viewport.rect.width;

        float maxDist = falloffDistance > 0f ? falloffDistance : viewportSize * 0.45f;
        maxDist = Mathf.Max(10f, maxDist);

        float hideDist = disappearDistance > 0f ? disappearDistance : viewportSize * 0.5f;
        hideDist = Mathf.Max(10f, hideDist);
        float fadeRange = Mathf.Clamp(disappearFadeRange, 1f, hideDist);

        float lerpFactor = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);

        for (int i = 0; i < items.Count; i++)
        {
            ItemVisual item = items[i];
            if (item.rect == null) continue;

            float itemPosInViewport = axis == ScrollAxis.Vertical
                ? content.anchoredPosition.y + item.rect.localPosition.y
                : content.anchoredPosition.x + item.rect.localPosition.x;

            float absDist = Mathf.Abs(itemPosInViewport);
            float normalizedDist = Mathf.Clamp01(absDist / maxDist);
            float t = Mathf.SmoothStep(0f, 1f, normalizedDist);

            float targetScale = Mathf.Lerp(selectedScale, unselectedScale, t);
            float targetAlpha = Mathf.Lerp(selectedAlpha, unselectedAlpha, t);

            if (item == selectedItem && normalizedDist < 0.15f)
            {
                targetScale = selectedScale;
                targetAlpha = selectedAlpha;
            }

            // 1 = fully visible, 0 = completely gone (too far from center)
            float visibility = 1f - Mathf.InverseLerp(hideDist - fadeRange, hideDist, absDist);
            visibility = Mathf.SmoothStep(0f, 1f, visibility);
            targetAlpha *= visibility;

            item.rect.localScale = Vector3.Lerp(
                item.rect.localScale,
                Vector3.one * targetScale,
                lerpFactor
            );

            if (item.canvasGroup != null)
            {
                item.canvasGroup.alpha = Mathf.Lerp(item.canvasGroup.alpha, targetAlpha, lerpFactor);

                // Hidden items must not catch mouse hover/clicks.
                // Don't touch "interactable": it would make gamepad/keyboard navigation skip the item.
                item.canvasGroup.blocksRaycasts = visibility > 0.05f;
            }
        }
    }
    public bool CanSelectFromPointer()
    {
        return selectOnPointerHover && mouseMovedCooldown > 0f;
    }
    }

    public class ViewportHoverSelect : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler
    {
        private ViewportCenterSelector owner;

        public void Init(ViewportCenterSelector selector)
        {
            owner = selector;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            TrySelect();
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            TrySelect();
        }

        private void TrySelect()
        {
            if (owner != null && owner.CanSelectFromPointer() && EventSystem.current != null)
            {
                if (EventSystem.current.currentSelectedGameObject != gameObject)
                    EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }
    }