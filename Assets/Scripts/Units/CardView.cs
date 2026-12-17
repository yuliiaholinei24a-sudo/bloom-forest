using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Button), typeof(CanvasGroup))]
public class CardView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Що показувати (перетягни дочірні об'єкти карти)")]
    [SerializeField] Image portrait;
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text costText;

    [Header("Кольори фону карти")]
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color selectedColor = new Color(1f, 0.85f, 0.35f);

    Button button;
    Image background;
    CanvasGroup group;
    bool skinned;
    bool pond;

    Action<PointerEventData> beginDragCallback;
    Action<PointerEventData> dragCallback;
    Action<PointerEventData> endDragCallback;

    public Sprite PortraitSprite { get { return portrait != null ? portrait.sprite : null; } }

    public Transform PortraitParent { get { return portrait != null && portrait.transform.parent != null ? portrait.transform.parent : transform; } }

    public TMP_Text CostLabel { get { return costText; } }

    void Awake()
    {
        Cache();
    }

    void Cache()
    {
        if (button != null) return;
        button = GetComponent<Button>();
        background = GetComponent<Image>();
        group = GetComponent<CanvasGroup>();

        pond = PondSkin.Active;
        if (pond)
        {
            PondSkin.Apply(background, portrait, nameText, costText);
            return;
        }

        skinned = CardSkin.Active;
        if (skinned) CardSkin.Apply(background, portrait, nameText, costText);
    }

    public void Init(Action onClick, Action<PointerEventData> onBeginDrag = null,
                     Action<PointerEventData> onDrag = null, Action<PointerEventData> onEndDrag = null)
    {
        Cache();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            SoundFx.Play(SoundId.Select);
            onClick();
        });

        beginDragCallback = onBeginDrag;
        dragCallback = onDrag;
        endDragCallback = onEndDrag;
    }

    public void OnBeginDrag(PointerEventData eventData) { if (beginDragCallback != null) beginDragCallback(eventData); }
    public void OnDrag(PointerEventData eventData) { if (dragCallback != null) dragCallback(eventData); }
    public void OnEndDrag(PointerEventData eventData) { if (endDragCallback != null) endDragCallback(eventData); }

    public void Show(CardData card)
    {
        Cache();
        gameObject.SetActive(card != null);
        if (card == null) return;

        if (nameText != null) nameText.text = card.displayName;
        if (costText != null) costText.text = card.cost.ToString();

        if (portrait != null)
        {
            Sprite sprite = SpriteFor(card);
            portrait.sprite = sprite;
            portrait.enabled = sprite != null;
            portrait.preserveAspect = true;
            if (pond) PondSkin.FitPortrait(portrait, sprite);
            else if (skinned) CardSkin.FitPortrait(portrait, sprite);
        }

        SetSelected(false);
        SetAffordable(true);
    }

    public void SetSelected(bool selected)
    {
        Cache();
        if (pond)
        {
            PondSkin.SetSelected(portrait, selected);
            return;
        }
        if (background == null) return;

        if (skinned) background.color = selected ? CardSkin.SelectedTint : Color.white;
        else background.color = selected ? selectedColor : normalColor;
    }

    public bool IsLifted { get; private set; }

    public void SetLifted(bool lifted)
    {
        IsLifted = lifted;
        Cache();
        if (!pond) return;
        PondSkin.SetLifted(portrait, nameText, lifted);
        if (!lifted && gameObject.activeInHierarchy) StartCoroutine(PondSkin.Hop(portrait));
    }

    public void SetAffordable(bool affordable)
    {
        Cache();
        group.alpha = affordable ? 1f : 0.5f;
    }

    public static Sprite SpriteFor(CardData card)
    {
        if (card == null) return null;

        UnitData unit = card as UnitData;
        if (unit != null)
        {
            Sprite pixel = CardSkin.PixelPortrait(unit);
            if (pixel != null) return pixel;
        }

        SpellData spell = card as SpellData;
        if (spell != null)
        {
            Sprite art = SpellIcons.For(spell);
            if (art != null) return art;
        }

        if (card.portrait != null) return card.portrait;

        if (spell != null) return PixelSprites.IconFor(spell);

        if (unit == null || unit.playerPrefab == null) return null;
        SpriteRenderer sr = unit.playerPrefab.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.sprite : null;
    }
}
