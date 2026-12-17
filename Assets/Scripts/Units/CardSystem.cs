using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CardSystem : MonoBehaviour
{
    [Header("Зв'язки")]
    [SerializeField] EnergySystem energy;
    [SerializeField] UnitSpawner spawner;

    [Header("Колода: перші карти йдуть у руку, решта чекає в черзі")]
    [SerializeField] CardData[] deck;

    [Header("Рука: кнопки-карти внизу екрана")]
    [SerializeField] CardView[] slots;

    [Header("Вибір дороги: зони з'являються, коли вибрано карту-юніта (0 = верхня, 1 = нижня)")]
    [SerializeField] Button[] laneZones;

    [Header("Підсвітка зон")]
    [Tooltip("Колір зони, поки карта вибрана")]
    [SerializeField] Color zoneColor = new Color(1f, 1f, 1f, 0.12f);
    [Tooltip("Колір зони, над якою зараз карта (її відпустиш сюди)")]
    [SerializeField] Color zoneHoverColor = new Color(1f, 0.85f, 0.35f, 0.4f);

    [Header("Картинка, що летить за курсором під час перетягування юніта")]
    [SerializeField] Vector2 ghostSize = new Vector2(170f, 170f);
    [SerializeField, Range(0f, 1f)] float ghostAlpha = 0.85f;

    readonly Queue<CardData> queue = new Queue<CardData>();
    CardData[] hand;
    Image[] zoneImages;
    RectTransform handRect;
    int selected = -1;
    int dragIndex = -1;
    RectTransform ghost;
    int liftedIndex = -1;
    SpellPreview spellPreview;

    public CardView[] Slots { get { return slots; } }

    public CardData NextCard { get { return queue.Count > 0 ? queue.Peek() : null; } }

    public bool ChoosingLane
    {
        get { return selected >= 0 && hand != null && hand[selected] != null && !(hand[selected] is SpellData); }
    }

    public int HoveredLane { get; private set; }

    public Sprite SelectedPortrait
    {
        get { return selected >= 0 && slots != null ? slots[selected].PortraitSprite : null; }
    }

    public int SelectedCost
    {
        get { return selected >= 0 && hand != null && hand[selected] != null ? hand[selected].cost : 0; }
    }

    public event System.Action<int> UnitPlayed;

    void Start()
    {
        if (energy == null || spawner == null || deck == null || deck.Length == 0 || slots == null || slots.Length == 0)
        {
            Debug.LogError("CardSystem: заповни Energy, Spawner, Deck і Slots в Inspector");
            enabled = false;
            return;
        }

        handRect = slots[0].transform.parent as RectTransform;
        HoveredLane = -1;

        hand = new CardData[slots.Length];
        for (int i = 0; i < deck.Length; i++)
        {
            if (i < hand.Length) hand[i] = deck[i];
            else queue.Enqueue(deck[i]);
        }

        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            slots[i].Init(
                () => OnCardClicked(index),
                e => OnBeginDrag(index, e),
                e => OnDrag(index, e),
                e => OnEndDrag(index, e));
            slots[i].Show(hand[i]);
        }

        int zoneCount = laneZones != null ? laneZones.Length : 0;
        zoneImages = new Image[zoneCount];
        for (int i = 0; i < zoneCount; i++)
        {
            if (laneZones[i] == null) continue;
            int lane = i;
            zoneImages[i] = laneZones[i].GetComponent<Image>();
            laneZones[i].onClick.AddListener(() => OnLaneClicked(lane));
        }

        Deselect();
    }

    void Update()
    {
        int energyNow = energy.GetCurrentEnergyInt();
        for (int i = 0; i < slots.Length; i++)
        {
            if (hand[i] != null) slots[i].SetAffordable(energyNow >= hand[i].cost);
        }

        if (Time.timeScale <= 0f && (dragIndex >= 0 || selected >= 0)) Deselect();

        if (selected >= 0 && dragIndex < 0 && ChoosingLane) HighlightZones(LaneAt(PointerPosition()));
    }

    static Vector2 PointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        return mouse != null ? mouse.position.ReadValue() : new Vector2(-1f, -1f);
#else
        return Input.mousePosition;
#endif
    }

    void OnCardClicked(int index)
    {
        if (dragIndex >= 0) return;
        if (Time.timeScale <= 0f) return;
        if (hand[index] == null) return;
        if (hand[index] is SpellData) return;

        if (selected == index)
        {
            Deselect();
            return;
        }

        if (energy.GetCurrentEnergyInt() < hand[index].cost) return;

        Select(index);
    }

    void OnLaneClicked(int lane)
    {
        if (Time.timeScale <= 0f || selected < 0) return;

        CardData card = hand[selected];
        if (card == null || !energy.TrySpendEnergy(card.cost))
        {
            Deselect();
            return;
        }

        Play(card, lane);
        Cycle(selected);
        Deselect();
    }

    void OnBeginDrag(int index, PointerEventData e)
    {
        if (Time.timeScale <= 0f || hand[index] == null) return;
        if (energy.GetCurrentEnergyInt() < hand[index].cost) return;

        dragIndex = index;
        Select(index);

        SpellData spell = hand[index] as SpellData;
        if (spell != null) CreateSpellPreview(spell);
        else CreateGhost(index);
        Lift(index);

        UpdateDrag(e.position);
    }

    void OnDrag(int index, PointerEventData e)
    {
        if (dragIndex != index) return;
        UpdateDrag(e.position);
    }

    void OnEndDrag(int index, PointerEventData e)
    {
        if (dragIndex != index) return;

        SpellData spell = hand[index] as SpellData;
        if (spell != null)
        {
            Vector2 world;
            bool ok = IsOverArena(e.position) && ScreenToWorld(e.position, out world);
            dragIndex = -1;
            DestroySpellPreview();

            if (ok)
            {
                ScreenToWorld(e.position, out world);
                PlaySpell(spell, world);
            }
            else
            {
                Deselect();
            }
            return;
        }

        int lane = LaneAt(e.position);
        dragIndex = -1;
        DestroyGhost();

        if (lane >= 0) OnLaneClicked(lane);
        else Deselect();
    }

    void UpdateDrag(Vector2 screenPos)
    {
        SpellData spell = selected >= 0 ? hand[selected] as SpellData : null;
        if (spell != null)
        {
            Vector2 world;
            if (spellPreview != null && ScreenToWorld(screenPos, out world)) spellPreview.MoveTo(world);
            return;
        }

        if (ghost != null) ghost.position = new Vector3(screenPos.x, screenPos.y, 0f);
        HighlightZones(LaneAt(screenPos));
    }

    int LaneAt(Vector2 screenPos)
    {
        if (laneZones == null) return -1;
        for (int i = 0; i < laneZones.Length; i++)
        {
            if (laneZones[i] == null) continue;
            RectTransform rt = (RectTransform)laneZones[i].transform;
            if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null)) return i;
        }
        return -1;
    }

    bool IsOverArena(Vector2 screenPos)
    {
        if (handRect == null) return true;
        Vector3[] corners = new Vector3[4];
        handRect.GetWorldCorners(corners);
        return screenPos.y > corners[1].y;
    }

    bool ScreenToWorld(Vector2 screenPos, out Vector2 world)
    {
        world = Vector2.zero;
        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 p = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(cam.transform.position.z)));
        world = new Vector2(p.x, p.y);
        return true;
    }

    void CreateGhost(int index)
    {
        DestroyGhost();

        Sprite sprite = slots[index].PortraitSprite;
        Canvas canvas = slots[index].GetComponentInParent<Canvas>();
        if (sprite == null || canvas == null) return;

        if (PondSkin.Active)
        {
            UnitData unit = hand[index] as UnitData;
            ghost = PondGhost.Create(sprite, canvas.rootCanvas.transform, 1f, unit != null ? unit.framesFolder : null,
                                     slots[index].PortraitParent);
            return;
        }

        GameObject go = new GameObject("DragGhost", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.rootCanvas.transform, false);

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, ghostAlpha);

        ghost = (RectTransform)go.transform;
        ghost.sizeDelta = ghostSize;
    }

    void DestroyGhost()
    {
        if (ghost != null) Destroy(ghost.gameObject);
        ghost = null;
        Land();
    }

    void Lift(int index)
    {
        Land();
        if (!PondSkin.Active || slots == null || index < 0 || index >= slots.Length) return;
        liftedIndex = index;
        slots[index].SetLifted(true);
    }

    void Land()
    {
        if (liftedIndex < 0) return;
        if (slots != null && liftedIndex < slots.Length && slots[liftedIndex] != null) slots[liftedIndex].SetLifted(false);
        liftedIndex = -1;
    }

    void CreateSpellPreview(SpellData spell)
    {
        DestroySpellPreview();
        spellPreview = SpellPreview.Create(spell);
    }

    void DestroySpellPreview()
    {
        if (spellPreview != null) Destroy(spellPreview.gameObject);
        spellPreview = null;
        Land();
    }

    void Play(CardData card, int lane)
    {
        UnitData unit = card as UnitData;
        if (unit == null) return;
        spawner.SpawnAtLaneStart(unit, Team.Player, lane);
        if (UnitPlayed != null) UnitPlayed(lane);
    }

    void PlaySpell(SpellData spell, Vector2 world)
    {
        if (Time.timeScale <= 0f || selected < 0) return;

        CardData card = hand[selected];
        if (card == null || !energy.TrySpendEnergy(card.cost))
        {
            Deselect();
            return;
        }

        SoundFx.PlaySpell(spell);
        SpellInstance.Cast(spell, Team.Player, world);
        Cycle(selected);
        Deselect();
    }

    void Cycle(int slot)
    {
        queue.Enqueue(hand[slot]);
        hand[slot] = queue.Dequeue();
        slots[slot].Show(hand[slot]);
    }

    void Select(int index)
    {
        selected = index;
        for (int i = 0; i < slots.Length; i++) slots[i].SetSelected(i == index);

        if (hand[index] is SpellData)
        {
            SetLaneZonesActive(false);
        }
        else
        {
            HighlightZones(-1);
            SetLaneZonesActive(true);
        }
    }

    void Deselect()
    {
        selected = -1;
        dragIndex = -1;
        HoveredLane = -1;
        DestroyGhost();
        DestroySpellPreview();
        for (int i = 0; i < slots.Length; i++) slots[i].SetSelected(false);
        SetLaneZonesActive(false);
    }

    void HighlightZones(int hovered)
    {
        HoveredLane = hovered;
        if (zoneImages == null) return;
        for (int i = 0; i < zoneImages.Length; i++)
        {
            if (zoneImages[i] == null) continue;
            Color color = i == hovered ? zoneHoverColor : zoneColor;
            if (LaneGuide.Replaces) color.a = 0f;
            zoneImages[i].color = color;
        }
    }

    void SetLaneZonesActive(bool active)
    {
        if (laneZones == null) return;
        for (int i = 0; i < laneZones.Length; i++)
        {
            if (laneZones[i] != null) laneZones[i].gameObject.SetActive(active);
        }
    }
}
