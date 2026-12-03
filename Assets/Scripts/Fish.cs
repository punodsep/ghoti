using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class Fish : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;

    // Overall fish size multiplier (applies to both the sprite and the collider)
    private const float FishScale = 0.88f;

    // Collider is a bit larger than the equal-area circle so fins/tails don't overlap other fish
    private const float ColliderScale = 1.12f;

    private static int nextUid;
    private int uid;
    private CircleCollider2D circle;
    private Vector3 visualScale = Vector3.one;
    private float baseLinearDamping;
    private float baseAngularDamping;
    private float slowUntil;
    private Coroutine slowRoutine;

    public Rigidbody2D Body { get; private set; }
    public FishData Data { get; private set; }
    public FishAbility Ability => Data != null ? Data.ability : null;
    public int Tier { get; private set; }
    public float Diameter { get; private set; }
    public float Radius => Diameter * 0.5f;
    public bool IsDropped { get; private set; }
    public float DroppedTime { get; private set; }
    public bool IsMerged { get; private set; }

    /// ลำดับการเข้าโหล (น้อย = เข้าก่อน) ใช้ตัดสินกรณีเกิดพร้อมกัน
    public int SpawnOrder => uid;

    /// ปลาที่อยู่ในโหล ปล่อยแล้ว และยังไม่ถูกรวม/ลบ
    public bool IsInPlay => IsDropped && !IsMerged && gameObject.activeInHierarchy;

    /// สถานะของ ability แบบครั้งเดียวต่อปลา 1 ตัว (เช่น Manta Ray สลับที่ได้ครั้งเดียว)
    public bool AbilityUsed { get; set; }

    private void Awake()
    {
        Body = GetComponent<Rigidbody2D>();
        circle = GetComponent<CircleCollider2D>();
        uid = nextUid++;
        baseLinearDamping = Body.linearDamping;
        baseAngularDamping = Body.angularDamping;
    }

    public void Init(FishData data, int tier, float diameter, bool held)
    {
        Data = data;
        Tier = tier;
        Diameter = diameter;
        float d = diameter * FishScale;   // actual drawn/collider size

        // Hitbox = ขนาดของ layer (diameter) ส่วนรูปถูกขยาย/เลื่อนให้ "ตัวปลาจริง" พอดีกับวงกลมนั้น
        visual.sprite = data.sprite;
        Vector2 spriteSize = data.sprite.bounds.size;
        float spriteMax = Mathf.Max(spriteSize.x, spriteSize.y);
        float bodyRadius = Mathf.Max(0.01f, data.hitboxRadius) * spriteMax;
        float s = d * 0.5f / bodyRadius;
        visualScale = Vector3.one * s;
        visual.transform.localScale = visualScale;
        visual.transform.localPosition = -(Vector3)(data.hitboxOffset * spriteMax * s);

        // Smaller fish draw in front of bigger ones, so a big fish never hides a small one
        visual.sortingOrder = 60 - Mathf.RoundToInt(diameter * 10f);

        circle.radius = d * 0.5f * ColliderScale;
        circle.offset = Vector2.zero;

        // ปลาใหญ่หนักกว่า (ตามพื้นที่) → ดันปลาเล็กออกได้แบบ Suika
        Body.mass = Mathf.Max(0.05f, diameter * diameter);

        UpdateHat();

        if (held)
        {
            Body.simulated = false;   // ถือค้างอยู่: ไม่ชน ไม่ตก
        }

        if (Ability != null)
        {
            Ability.OnSpawned(this);
        }
    }

    // ---------------------------------------------------------------- หมวกซานต้า (กิจกรรม Remote Config)
    // ภาพล้วน: เป็นลูกของ visual มี SpriteRenderer อย่างเดียว ไม่มี Collider จึงไม่กระทบ hitbox/ฟิสิกส์

    private SpriteRenderer hat;

    private void OnEnable()
    {
        GameConfig.Changed += UpdateHat;
    }

    private void OnDisable()
    {
        GameConfig.Changed -= UpdateHat;
    }

    private void UpdateHat()
    {
        if (Data == null || visual == null || visual.sprite == null) return;

        bool want = GameConfig.ChristmasHats;
        if (!want)
        {
            if (hat != null) hat.gameObject.SetActive(false);
            return;
        }

        if (hat == null)
        {
            GameObject go = new GameObject("SantaHat");
            go.transform.SetParent(visual.transform, false);
            hat = go.AddComponent<SpriteRenderer>();
            hat.sprite = SantaHatSprite.Pick(uid);   // แต่ละตัวได้หมวกต่างสี
        }

        // ปลาในเกมหันหัวไปทางซ้าย: วางหมวกบนหัว (ตำแหน่งเป็นสัดส่วนของสไปรต์ปลา)
        // รูปหมวกกว้าง 1 หน่วย pivot กลางรูป — ศูนย์กลางขอบขนอยู่ที่ (-0.03, -0.28) จากกลางรูป
        Bounds b = visual.sprite.bounds;
        float m = Mathf.Max(b.size.x, b.size.y);
        float hatWidth = 0.36f * m;
        Quaternion rot = Quaternion.Euler(0f, 0f, 12f);
        Vector3 head = b.center + new Vector3(-0.27f * m, 0.11f * m, 0f);   // จุดบนหัวที่ขอบหมวกจะวางอยู่
        Transform t = hat.transform;
        t.localPosition = head + rot * new Vector3(0.03f, 0.28f, 0f) * hatWidth;
        t.localRotation = rot;
        t.localScale = Vector3.one * hatWidth;

        hat.sortingLayerID = visual.sortingLayerID;
        hat.sortingOrder = visual.sortingOrder + 1;
        hat.gameObject.SetActive(true);
    }

    public void Release()
    {
        Body.simulated = true;
        Body.linearVelocity = Vector2.zero;
        IsDropped = true;
        DroppedTime = Time.time;
    }

    public void MarkMerged()
    {
        IsMerged = true;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!IsInPlay) return;
        if (!collision.collider.TryGetComponent(out Fish other)) return;
        if (!other.IsInPlay) return;

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.IsGameOver) return;

        // 1) On Collision
        if (Ability != null)
        {
            Ability.OnCollision(this, other, gm);
            if (!IsInPlay || !other.IsInPlay) return;   // ability อาจรวม/ลบไปแล้ว
        }

        // 2) Merge — ทั้งสองตัวได้ callback นี้ ให้ตัวที่เข้าโหลก่อนเป็นคนจัดการ
        if (uid > other.uid) return;
        if (!gm.CanMerge(this, other)) return;

        gm.MergeFish(this, other, false);
    }

    /// ทำให้ปลาช้าลง (ความเร็ว x factor) และหน่วงไว้ช่วงหนึ่ง เรียกซ้ำ = รีเฟรชเวลา
    public void Slow(float factor, float duration, float extraDamping = 6f)
    {
        Body.linearVelocity *= factor;
        Body.angularVelocity *= factor;
        Body.linearDamping = baseLinearDamping + extraDamping;
        Body.angularDamping = baseAngularDamping + extraDamping;

        slowUntil = Time.time + duration;
        if (slowRoutine == null)
        {
            slowRoutine = StartCoroutine(SlowRoutine());
        }
    }

    private IEnumerator SlowRoutine()
    {
        while (Time.time < slowUntil)
        {
            yield return null;
        }
        Body.linearDamping = baseLinearDamping;
        Body.angularDamping = baseAngularDamping;
        slowRoutine = null;
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.UnregisterFish(this);
        }
    }

    public void PlayPop()
    {
        StartCoroutine(PopRoutine());
    }

    private IEnumerator PopRoutine()
    {
        const float duration = 0.18f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - k) * (1f - k);
            visual.transform.localScale = visualScale * Mathf.Lerp(0.5f, 1f, eased);
            yield return null;
        }
        visual.transform.localScale = visualScale;
    }
}
