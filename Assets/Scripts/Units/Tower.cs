using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;




[RequireComponent(typeof(Health))]
public class Tower : MonoBehaviour, ITargetable
{
    [Header("Сторона й тип")]
    [SerializeField] Team team = Team.Player;
    [SerializeField] bool isMainBuilding;

    [Header("Характеристики (вежа: 1500/60/0.9/5.5, Головна: 3000/80/1.0/6.5)")]
    [SerializeField] float maxHp = 1500f;
    [SerializeField] float damage = 60f;
    [SerializeField] float attackInterval = 0.9f;
    [SerializeField] float attackRange = 5.5f;
    [SerializeField] float bodyRadius = 1f;
    [SerializeField] float hitDelay = 0.15f;
    [SerializeField] Projectile projectilePrefab;   
    [SerializeField] float projectileSpeed = 12f;

    [Header("Руйнування: 8 спрайтів від цілого (0) до руїн (7)")]
    [SerializeField] SpriteRenderer spriteRenderer;

    [Header("Плавне руйнування")]
    [Tooltip("Папка в Assets/StreamingAssets з готовими кадрами руйнування (frame_0.png, frame_1.png ... і info.txt). Порожньо: Головна споруда гравця бере BloomHouseRuin, ворожа бере GloomHouseRuin, а звичайна вежа шукає папку з таким самим іменем, як у її об'єкта в сцені (наприклад Bloom_LeftTower). Якщо папки немає, споруда руйнується по спрайтах зі списку вище (теж плавно, але з меншою кількістю кадрів)")]
    [SerializeField] string ruinFramesFolder = "";
    [Tooltip("Тільки для звичайних веж із готовими кадрами: на скільки одиниць HP-бар стоїть вище верхівки цілої вежі. 0 = не чіпати, бар лишається там, де його поставили в сцені")]
    [SerializeField] float healthBarGap = 0.3f;
    [Tooltip("Скільки секунд триває остаточний обвал, коли HP впало до нуля")]
    [SerializeField] float collapseTime = 1.6f;

    const float ScanInterval = 0.2f;
    const float HitTolerance = 0.3f;

    
    const int StandingStages = 6;

    Health health;
    ITargetable target;
    float scanTimer;
    float cooldown;
    bool hitPending;
    float hitTimer;
    ITargetable hitTarget;

    
    Sprite[] frames;              
    bool ownsFrames;              
    int standingLast;             
    float stepsPerStage;          
    float pos;                    
    Transform visual;             
    SpriteRenderer layerA;        
    SpriteRenderer layerB;        
    Color baseColor = Color.white;
    float barTop = -1f;           
    int lastStage;                
    bool collapseStarted;
    float collapseBurstTimer;
    int collapseBursts;
    float shakeAmp;               
    float shakeClock;
    Color dustColor;
    Color[] debrisColors;

    SquirrelWindow squirrel;      

    public event System.Action<Tower> Destroyed;

    public bool IsMainBuilding { get { return isMainBuilding; } }
    public Health Health { get { return health; } }

    
    public TargetMask Kind { get { return TargetMask.Building; } }
    public Team Team { get { return team; } }
    public Vector2 Position { get { return transform.position; } }
    public float Radius { get { return bodyRadius; } }
    public float CurrentHp { get { return health.CurrentHp; } }
    public bool IsDead { get { return health.IsDead; } }
    public void TakeDamage(float amount) { health.TakeDamage(amount); }

    void Awake()
    {
        health = GetComponent<Health>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    void Start()
    {
        health.Init(maxHp);
        health.Damaged += OnDamaged;
        health.Died += OnDied;
        UnitRegistry.Register(this);
        SetupVisual();
        scanTimer = Random.Range(0f, ScanInterval);
    }

    void Update()
    {
        UpdateVisual();                        

        if (health.IsDead) return;
        float dt = Time.deltaTime;

        cooldown = Mathf.Max(0f, cooldown - dt);

        if (hitPending)
        {
            hitTimer -= dt;
            if (hitTimer <= 0f)
            {
                hitPending = false;
                ApplyHit();
            }
        }

        
        if (target != null && (target.IsDead || UnitRegistry.EdgeDistance(Position, target) > attackRange))
        {
            target = null;
            scanTimer = 0f;
        }

        scanTimer -= dt;
        if (target == null && scanTimer <= 0f)
        {
            scanTimer = ScanInterval;
            target = UnitRegistry.FindNearest(Position, team,
                TargetMask.GroundUnit | TargetMask.AirUnit, attackRange);
        }

        if (target != null && !hitPending && cooldown <= 0f)
        {
            hitPending = true;
            hitTarget = target;
            hitTimer = hitDelay;
            cooldown = attackInterval;
            if (squirrel != null) squirrel.OnAttackStart();   
        }
    }

    void ApplyHit()
    {
        ITargetable t = hitTarget;
        hitTarget = null;

        if (health.IsDead || t == null || t.IsDead) return;
        if (UnitRegistry.EdgeDistance(Position, t) > attackRange + HitTolerance) return;

        if (squirrel != null)
        {
            squirrel.Throw(t, damage);           
        }
        else if (projectilePrefab != null)
        {
            Projectile p = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
            p.Init(t, damage, projectileSpeed);
        }
        else
        {
            t.TakeDamage(damage);
        }
    }

    void OnDamaged(float amount)
    {
        if (frames == null) return;
        
        shakeAmp = Mathf.Max(shakeAmp, Mathf.Min(0.05f, 0.01f + amount / Mathf.Max(1f, maxHp) * 0.5f));
    }

    void OnDied()
    {
        UnitRegistry.Unregister(this);
        if (Destroyed != null) Destroyed(this);   
        
    }

    void OnDestroy()
    {
        UnitRegistry.Unregister(this);

        if (ownsFrames && frames != null)
        {
            foreach (Sprite s in frames)
            {
                if (s == null) continue;
                Texture2D tex = s.texture;
                Destroy(s);
                if (tex != null) Destroy(tex);
            }
        }
    }

    
    
    
    
    
    
    
    
    

    void SetupVisual()
    {
        if (spriteRenderer == null) return;

        
        string folder = ruinFramesFolder;
        if (string.IsNullOrEmpty(folder) && isMainBuilding) folder = team == Team.Player ? "BloomHouse" : "GloomHouse";
        else if (string.IsNullOrEmpty(folder)) folder = gameObject.name;   

        int collapseSteps = 1;
        folder = ArtStyle.Folder(folder);                                  
        if (!string.IsNullOrEmpty(folder)) frames = LoadFrames(folder, out collapseSteps, out barTop);
        ownsFrames = frames != null;
        if (frames == null) return;

        standingLast = Mathf.Max(1, frames.Length - 1 - collapseSteps);
        stepsPerStage = standingLast / (float)StandingStages;

        
        GameObject go = new GameObject("StageVisual");
        visual = go.transform;
        visual.SetParent(spriteRenderer.transform, false);
        baseColor = spriteRenderer.color;
        layerA = MakeLayer("StageA", 0);
        layerB = MakeLayer("StageB", 1);
        spriteRenderer.enabled = false;

        
        if (team == Team.Player)
        {
            dustColor = new Color(0.66f, 0.6f, 0.52f, 0.55f);
            debrisColors = new Color[]
            {
                new Color(0.45f, 0.4f, 0.36f), new Color(0.72f, 0.32f, 0.22f),
                new Color(0.86f, 0.72f, 0.34f), new Color(0.3f, 0.25f, 0.2f)
            };
        }
        else
        {
            dustColor = new Color(0.34f, 0.3f, 0.37f, 0.6f);
            debrisColors = new Color[]
            {
                new Color(0.16f, 0.14f, 0.18f), new Color(0.3f, 0.27f, 0.33f),
                new Color(0.45f, 0.22f, 0.65f), new Color(0.12f, 0.1f, 0.14f)
            };
        }

        if (ownsFrames) PlaceHealthBar();
        if (ownsFrames) ChimneySmoke.TryAttach(this, spriteRenderer, folder);   
        if (ownsFrames) squirrel = SquirrelWindow.TryAttach(this, layerA, folder);   
        if (ownsFrames) WindowLights.TryAttach(this, layerA, folder);    

        pos = TargetPos();
        lastStage = StageOf(pos);
        ShowFrames();
    }

    
    
    
    void PlaceHealthBar()
    {
        if (isMainBuilding || healthBarGap <= 0f) return;
        Canvas barCanvas = GetComponentInChildren<Canvas>();
        if (barCanvas == null) return;
        RectTransform rt = barCanvas.transform as RectTransform;
        if (rt == null) return;

        float top = barTop > 0f ? barTop : frames[0].bounds.max.y;   
        Vector2 p = rt.anchoredPosition;
        p.y = top + healthBarGap;
        rt.anchoredPosition = p;
    }

    SpriteRenderer MakeLayer(string layerName, int orderOffset)
    {
        GameObject go = new GameObject(layerName);
        go.transform.SetParent(visual, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sharedMaterial = spriteRenderer.sharedMaterial;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + orderOffset;   
        sr.flipX = spriteRenderer.flipX;
        sr.flipY = spriteRenderer.flipY;
        sr.maskInteraction = spriteRenderer.maskInteraction;
        sr.color = baseColor;
        return sr;
    }

    
    float TargetPos()
    {
        return (1f - health.Fraction) * standingLast;
    }

    
    int StageOf(float p)
    {
        if (p >= standingLast) return StandingStages + 1;
        return Mathf.Min(StandingStages, Mathf.FloorToInt(p / stepsPerStage));
    }

    void UpdateVisual()
    {
        if (frames == null || layerA == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   
        int last = frames.Length - 1;

        
        float targetPos;
        float speed;
        if (health.IsDead)
        {
            targetPos = last;
            if (pos < standingLast)
            {
                
                speed = Mathf.Max(10f, (standingLast - pos) / 0.7f);
            }
            else
            {
                
                float span = Mathf.Max(1f, last - standingLast);
                float progress = Mathf.Clamp01((pos - standingLast) / span);
                speed = span / Mathf.Max(0.3f, collapseTime) * Mathf.Lerp(0.5f, 1.5f, progress);
            }
        }
        else
        {
            targetPos = TargetPos();
            float diff = targetPos - pos;
            speed = Mathf.Clamp(Mathf.Abs(diff) * 2.5f, 2f, 10f);   
        }

        pos = Mathf.MoveTowards(pos, targetPos, speed * dt);

        
        int stage = StageOf(pos);
        if (stage > lastStage)
        {
            if (stage > StandingStages) BeginCollapse();
            else StageBreak();
            lastStage = stage;
        }
        else if (stage < lastStage)
        {
            lastStage = stage;
        }

        if (collapseStarted && collapseBursts > 0)
        {
            collapseBurstTimer -= dt;
            if (collapseBurstTimer <= 0f)
            {
                collapseBurstTimer = 0.22f;
                collapseBursts--;
                SpawnDust(5, 0.1f, 1.5f, 0.4f, 0.1f, 1.1f);
                SpawnDebris(4, 3.5f, 0.2f, 0.7f);
                shakeAmp = Mathf.Max(shakeAmp, 0.06f);
            }
        }

        ShowFrames();
        ApplyShake(dt);
    }

    
    
    
    void ShowFrames()
    {
        int last = frames.Length - 1;
        int index = Mathf.Clamp(Mathf.RoundToInt(pos), 0, last);   

        if (layerA.sprite != frames[index]) layerA.sprite = frames[index];

        Color solid = baseColor;
        solid.a = 1f;                                              
        layerA.color = solid;
        if (layerB != null) layerB.enabled = false;                
    }

    void ApplyShake(float dt)
    {
        if (visual == null) return;

        
        if (collapseStarted && pos < frames.Length - 1)
        {
            float span = Mathf.Max(1f, frames.Length - 1 - standingLast);
            float left = 1f - Mathf.Clamp01((pos - standingLast) / span);
            shakeAmp = Mathf.Max(shakeAmp, 0.07f * left);
        }

        shakeAmp *= Mathf.Exp(-dt * 7f);
        if (shakeAmp < 0.0015f)
        {
            shakeAmp = 0f;
            visual.localPosition = Vector3.zero;
            return;
        }

        shakeClock += dt * 45f;
        float ox = (Mathf.PerlinNoise(shakeClock, 0.37f) - 0.5f) * 2f * shakeAmp;
        float oy = (Mathf.PerlinNoise(7.1f, shakeClock) - 0.5f) * 2f * shakeAmp * 0.6f;
        visual.position = visual.parent.position + new Vector3(ox, oy, 0f);   
    }

    
    void StageBreak()
    {
        SpawnDust(4, 0.09f, 1.1f, 0.38f, 0.1f, 0.9f);
        SpawnDebris(6, 3f, 0.35f, 0.85f);
        shakeAmp = Mathf.Max(shakeAmp, 0.09f);
    }

    
    void BeginCollapse()
    {
        collapseStarted = true;
        collapseBursts = 5;
        collapseBurstTimer = 0.22f;
        SpawnDust(22, 0.13f, 2f, 0.45f, 0.08f, 1.3f);
        SpawnDebris(26, 4.5f, 0.15f, 0.85f);
        shakeAmp = Mathf.Max(shakeAmp, 0.2f);
    }

    
    void SpawnDust(int count, float sizeK, float life, float spreadK, float heightK, float rise)
    {
        if (layerA == null) return;
        Bounds b = layerA.bounds;
        for (int i = 0; i < count; i++)
        {
            Vector2 p = new Vector2(
                b.center.x + Random.Range(-spreadK, spreadK) * b.size.x,
                b.min.y + b.size.y * (heightK + Random.Range(-0.03f, 0.1f)));
            Vector2 v = new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(0.2f, 1f) * rise);
            float size = b.size.x * sizeK * Random.Range(0.7f, 1.3f);
            PixelFx.Dust(p, dustColor, size, life * Random.Range(0.8f, 1.2f), v, true);
        }
    }

    
    void SpawnDebris(int count, float speed, float lowK, float highK)
    {
        if (layerA == null) return;
        Bounds b = layerA.bounds;
        for (int i = 0; i < count; i++)
        {
            Vector2 p = new Vector2(
                b.center.x + Random.Range(-0.28f, 0.28f) * b.size.x,
                b.min.y + b.size.y * Random.Range(lowK, highK));
            Vector2 v = new Vector2(Random.Range(-1f, 1f) * speed, Random.Range(0.4f, 1f) * speed * 1.4f);
            Color c = debrisColors[Random.Range(0, debrisColors.Length)];
            float size = b.size.x * Random.Range(0.012f, 0.028f);
            PixelFx.Debris(p, c, size, Random.Range(0.7f, 0.95f), v, true);
        }
    }

    
    
    
    
    
    
    static Sprite[] LoadFrames(string folder, out int collapseSteps, out float barTopUnits)
    {
        collapseSteps = 1;
        barTopUnits = -1f;
        bool pixel = false;
        float barTopPixels = -1f;
        int sheetCols = 0, cellW = 0, cellH = 0, sheetCount = 0;      
        string dir = Path.Combine(Application.streamingAssetsPath, folder);
        if (!Directory.Exists(dir)) return null;

        float ppu = 100f;
        Vector2 pivot = new Vector2(0.5f, 0.5f);

        string infoPath = Path.Combine(dir, "info.txt");
        if (File.Exists(infoPath))
        {
            foreach (string line in File.ReadAllLines(infoPath))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                float value;
                if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;

                if (key == "ppu") ppu = Mathf.Max(1f, value);
                else if (key == "pivotx") pivot.x = value;
                else if (key == "pivoty") pivot.y = value;
                else if (key == "collapse") collapseSteps = Mathf.Max(1, Mathf.RoundToInt(value));
                else if (key == "pixel") pixel = value > 0.5f;             
                else if (key == "sheetcols") sheetCols = Mathf.RoundToInt(value);   
                else if (key == "cellw") cellW = Mathf.RoundToInt(value);
                else if (key == "cellh") cellH = Mathf.RoundToInt(value);
                else if (key == "count") sheetCount = Mathf.RoundToInt(value);
                else if (key == "bartop") barTopPixels = value;            
            }
        }

        List<Sprite> list = new List<Sprite>();

        
        string sheetPath = Path.Combine(dir, "sheet.png");
        if (sheetCols > 0 && cellW > 0 && cellH > 0 && sheetCount > 0 && File.Exists(sheetPath))
        {
            Texture2D sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (sheet.LoadImage(File.ReadAllBytes(sheetPath), true))
            {
                sheet.name = "ruin_sheet";
                sheet.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;
                sheet.wrapMode = TextureWrapMode.Clamp;
                for (int i = 0; i < sheetCount; i++)
                {
                    int col = i % sheetCols;
                    int row = i / sheetCols;                              
                    Rect rect = new Rect(col * cellW, sheet.height - (row + 1) * cellH, cellW, cellH);
                    Sprite sp = Sprite.Create(sheet, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                    sp.name = "ruin_" + i;
                    list.Add(sp);
                }
                if (barTopPixels > 0f) barTopUnits = barTopPixels / ppu;
                return list.ToArray();
            }
            Destroy(sheet);
        }

        for (int i = 0; i < 256; i++)
        {
            string path = Path.Combine(dir, "frame_" + i + ".png");
            if (!File.Exists(path)) break;

            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(File.ReadAllBytes(path), true))      
            {
                Debug.LogWarning("Tower: не вдалося прочитати " + path);
                Destroy(texture);
                break;
            }

            texture.name = "ruin_" + i;
            texture.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;   
            texture.wrapMode = TextureWrapMode.Clamp;

            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                          pivot, ppu, 0, SpriteMeshType.FullRect);
            sprite.name = "ruin_" + i;
            list.Add(sprite);
        }

        if (list.Count < collapseSteps + 3)
        {
            Debug.LogWarning("Tower: у папці " + dir + " замало кадрів руйнування (" + list.Count + "). Беру спрайти зі сцени.");
            foreach (Sprite s in list) { Texture2D t = s.texture; Destroy(s); Destroy(t); }
            return null;
        }

        if (barTopPixels > 0f) barTopUnits = barTopPixels / ppu;
        return list.ToArray();
    }
}
