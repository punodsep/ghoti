using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// ฉากเปิดแคปซูลกาชา (สร้างทั้งหมดด้วยโค้ด ไม่ต้องมีรูปเพิ่ม):
///   มืด → แคปซูลหล่นลงมาเด้ง → สั่น (นานขึ้นตามความแรร์) → แฟลช + วงคลื่น + ฝาแคปซูลกระเด็น + รัศมีหมุน + ประกาย
///   → ปลาเด้งออกมาลอยเอื่อย → ข้อความ CONGRATULATIONS / ชื่อปลา / ความแรร์ → ปุ่ม OK
/// แตะหน้าจอระหว่างแคปซูลสั่น = ข้ามไปเปิดเลย
public class GachaRevealFX : MonoBehaviour
{
    private class Particle
    {
        public RectTransform rt;
        public Image img;
        public Vector2 vel;
        public float life, age, size, spin;
    }

    // ---- ตัวสร้าง ----
    public static GachaRevealFX Create(Canvas canvas, TMP_FontAsset font, Sprite externalButton = null)
    {
        externalButtonSprite = externalButton;
        GameObject go = new GameObject("GachaReveal", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        GachaRevealFX fx = go.AddComponent<GachaRevealFX>();
        fx.Build(font);
        go.SetActive(false);
        return fx;
    }

    // ---- องค์ประกอบ ----
    private CanvasGroup group;
    private Image dim;
    private RectTransform stage, capsule, topHalf, bottomHalf, rays, glow, ring, fishRt, sparkLayer;
    private Image raysImg, glowImg, ringImg, fishImg, flashImg, topImg, bottomImg;
    private TMP_Text titleText, nameText, subText, tagText;
    private RectTransform buttonRt;
    private Button okButton;
    private TMP_FontAsset font;

    private readonly List<Particle> particles = new List<Particle>();
    private Action onClosed;
    private bool skip;
    private bool revealed;
    private float raysSpin;
    private float fishBobTime;
    private Vector2 fishRest;
    private float shakeAmount;

    private static Sprite glowSprite, raysSprite, starSprite, ringSprite, topSprite, bottomSprite, buttonSprite;
    private static Color lastCapsuleColor = Color.clear;
    private static Sprite externalButtonSprite, bubbleSprite;

    private class Bubble
    {
        public RectTransform rt;
        public Image img;
        public float x0, y, rise, amp, freq, phase, age, size, alpha;
    }
    private readonly List<Bubble> bubbles = new List<Bubble>();
    private RectTransform bubbleLayer;
    private float bubbleTimer;
    private TMP_Text hintText;
    private bool ready, closing;
    private float hintTime;

    // ================================================================= สร้าง UI

    private void Build(TMP_FontAsset f)
    {
        font = f;
        EnsureSprites();

        group = GetComponent<CanvasGroup>();
        RectTransform rt = (RectTransform)transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        dim = GetComponent<Image>();
        dim.color = new Color(0.03f, 0.05f, 0.16f, 0.9f);
        dim.raycastTarget = true;

        bubbleLayer = NewRect("Bubbles", rt);
        bubbleLayer.anchorMin = Vector2.zero; bubbleLayer.anchorMax = Vector2.one;
        bubbleLayer.offsetMin = Vector2.zero; bubbleLayer.offsetMax = Vector2.zero;

        stage = NewRect("Stage", rt);
        stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
        stage.anchoredPosition = new Vector2(0f, 120f);

        glow = NewImage("Glow", stage, glowSprite, new Vector2(1300f, 1300f), out glowImg);
        rays = NewImage("Rays", stage, raysSprite, new Vector2(1700f, 1700f), out raysImg);
        fishRt = NewImage("Fish", stage, null, new Vector2(400f, 400f), out fishImg);
        fishImg.preserveAspect = true;

        capsule = NewRect("Capsule", stage);
        bottomHalf = NewImage("Bottom", capsule, bottomSprite, new Vector2(620f, 310f), out bottomImg);
        bottomHalf.pivot = new Vector2(0.5f, 1f);
        topHalf = NewImage("Top", capsule, topSprite, new Vector2(620f, 310f), out topImg);
        topHalf.pivot = new Vector2(0.5f, 0f);

        ring = NewImage("Ring", stage, ringSprite, new Vector2(500f, 500f), out ringImg);
        sparkLayer = NewRect("Sparks", stage);

        NewImage("Flash", rt, null, Vector2.zero, out flashImg);
        flashImg.rectTransform.anchorMin = Vector2.zero;
        flashImg.rectTransform.anchorMax = Vector2.one;
        flashImg.rectTransform.offsetMin = Vector2.zero;
        flashImg.rectTransform.offsetMax = Vector2.zero;
        flashImg.color = new Color(1f, 1f, 1f, 0f);

        titleText = NewText("Title", rt, 96f, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(1000f, 160f));
        nameText = NewText("Name", rt, 84f, new Vector2(0.5f, 0.5f), new Vector2(0f, -400f), new Vector2(1000f, 140f));
        subText = NewText("Sub", rt, 56f, new Vector2(0.5f, 0.5f), new Vector2(0f, -330f), new Vector2(1000f, 120f));
        tagText = NewText("Tag", rt, 52f, new Vector2(0.5f, 0.5f), new Vector2(330f, 390f), new Vector2(300f, 80f));

        // ปุ่ม OK (ส้ม มุมมน)
        GameObject btn = new GameObject("OkButton", typeof(RectTransform), typeof(Image), typeof(Button));
        btn.layer = gameObject.layer;
        buttonRt = (RectTransform)btn.transform;
        buttonRt.SetParent(rt, false);
        buttonRt.anchorMin = buttonRt.anchorMax = new Vector2(0.5f, 0f);
        buttonRt.anchoredPosition = new Vector2(0f, 330f);
        buttonRt.sizeDelta = new Vector2(520f, 150f);
        Image bi = btn.GetComponent<Image>();
        bi.sprite = externalButtonSprite != null ? externalButtonSprite : buttonSprite;
        bi.type = Image.Type.Sliced;
        okButton = btn.GetComponent<Button>();
        okButton.targetGraphic = bi;
        okButton.onClick.AddListener(Close);
        TMP_Text bt = NewText("Label", buttonRt, 72f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 130f));
        bt.text = "OK";
        bt.rectTransform.anchorMin = Vector2.zero; bt.rectTransform.anchorMax = Vector2.one;
        bt.rectTransform.offsetMin = Vector2.zero; bt.rectTransform.offsetMax = Vector2.zero;
        btn.SetActive(false);   // ไม่ใช้ปุ่ม OK แล้ว — แตะหน้าจอเพื่อออกแทน
        hintText = NewText("Hint", rt, 48f, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(900f, 90f));
        hintText.text = "Tap screen to exit";
        hintText.outlineWidth = 0f;
        hintText.color = new Color(1f, 1f, 1f, 0f);
        SetOutline(bt, externalButtonSprite != null ? new Color32(0xC2, 0x3A, 0x5A, 0xFF) : new Color32(0xB8, 0x4A, 0x10, 0xFF), 0.3f);
    }

    private RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private RectTransform NewImage(string name, Transform parent, Sprite sprite, Vector2 size, out Image img)
    {
        RectTransform rt = NewRect(name, parent);
        rt.sizeDelta = size;
        img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return rt;
    }

    private TMP_Text NewText(string name, Transform parent, float size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        RectTransform rt = NewRect(name, parent);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.enableAutoSizing = true;
        t.fontSizeMin = 24f;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static void SetOutline(TMP_Text t, Color32 color, float width)
    {
        t.outlineColor = color;
        t.outlineWidth = width;
    }

    // ================================================================= เล่น

    /// title = หัวข้อใหญ่ (เช่น CONGRATULATIONS!), sub = บรรทัดเล็กใต้ชื่อ (เช่น Duplicate: +20 Coins)
    public void Play(FishData fish, string title, string sub, bool isNew, Action closed)
    {
        StopAllCoroutines();
        ClearParticles();
        bubbleTimer = 0f;
        onClosed = closed;
        skip = false;
        revealed = false;

        FishRarity rarity = fish.rarity;
        Color rc = Palette(rarity);
        Color light = Color.Lerp(rc, Color.white, 0.55f);

        EnsureCapsuleSprites(rc);
        topImg.sprite = topSprite;
        bottomImg.sprite = bottomSprite;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        group.alpha = 0f;
        group.blocksRaycasts = true;
        dim.color = new Color(Mathf.Lerp(0.03f, rc.r, 0.12f), Mathf.Lerp(0.05f, rc.g, 0.12f), Mathf.Lerp(0.16f, rc.b, 0.2f), 0.9f);

        fishImg.sprite = fish.sprite;
        fishRt.anchoredPosition = Vector2.zero;
        fishRt.localScale = Vector3.zero;
        fishRt.localRotation = Quaternion.identity;
        fishImg.color = Color.white;

        capsule.anchoredPosition = new Vector2(0f, 1300f);
        capsule.localRotation = Quaternion.identity;
        capsule.localScale = Vector3.one;
        topHalf.anchoredPosition = Vector2.zero;
        topHalf.localRotation = Quaternion.identity;
        bottomHalf.anchoredPosition = Vector2.zero;
        topImg.color = Color.white;
        bottomImg.color = Color.white;

        glowImg.color = new Color(light.r, light.g, light.b, 0f);
        glow.localScale = Vector3.one * 0.5f;
        raysImg.color = new Color(light.r, light.g, light.b, 0f);
        rays.localScale = Vector3.one * 0.4f;
        ringImg.color = new Color(1f, 1f, 1f, 0f);
        flashImg.color = new Color(1f, 1f, 1f, 0f);

        titleText.text = fish.displayName;   // หัวข้อ = ชื่อปลา (ไม่มี CONGRATULATIONS แล้ว)
        nameText.text = "";
        subText.text = sub;
        tagText.text = isNew ? "NEW!" : "";
        titleText.color = new Color(1f, 1f, 1f, 0f);
        nameText.color = new Color(1f, 1f, 1f, 0f);
        subText.color = new Color(1f, 1f, 1f, 0f);
        tagText.color = new Color(1f, 0.35f, 0.4f, 0f);
        SetOutline(titleText, new Color32(0x4B, 0x1A, 0x8C, 0xFF), 0.35f);
        SetOutline(nameText, new Color32(0x2A, 0x4D, 0x6B, 0xFF), 0.3f);
        SetOutline(subText, new Color32(0x2A, 0x4D, 0x6B, 0xFF), 0.25f);
        SetOutline(tagText, Color.white, 0.25f);
        buttonRt.localScale = Vector3.zero;
        okButton.interactable = false;
        shakeAmount = 0f;
        ready = false;
        closing = false;
        hintTime = 0f;
        hintText.color = new Color(1f, 1f, 1f, 0f);

        StartCoroutine(Run(rarity, rc, light));
    }

    private static Color Palette(FishRarity r)
    {
        switch (r)
        {
            case FishRarity.Rare: return new Color32(0x4F, 0x8D, 0xF0, 0xFF);
            case FishRarity.Epic: return new Color32(0xA8, 0x5D, 0xF0, 0xFF);
            case FishRarity.Legendary: return new Color32(0xFF, 0xB8, 0x2E, 0xFF);
            default: return new Color32(0x3F, 0xC8, 0xE8, 0xFF);
        }
    }

    private IEnumerator Run(FishRarity rarity, Color rc, Color light)
    {
        float shakeTime = rarity == FishRarity.Legendary ? 2.0f : rarity == FishRarity.Epic ? 1.5f : rarity == FishRarity.Rare ? 1.15f : 0.85f;
        int sparkCount = rarity == FishRarity.Legendary ? 64 : rarity == FishRarity.Epic ? 44 : rarity == FishRarity.Rare ? 30 : 20;

        // 1) มืดลง
        yield return Tween(0.2f, t => group.alpha = t);

        // 2) แคปซูลหล่นลงมาเด้ง
        yield return Tween(0.6f, t => capsule.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(1300f, 0f, EaseOutBounce(t))));

        // 3) แคปซูลสั่น + แสงข้างในเริ่มลอดออกมา (กดข้ามได้)
        float elapsed = 0f;
        while (elapsed < shakeTime && !skip)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / shakeTime);
            float amp = Mathf.Lerp(4f, 16f, p * p);
            float freq = Mathf.Lerp(26f, 48f, p);
            capsule.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * freq) * amp);
            float pulse = 1f + Mathf.Sin(elapsed * freq * 0.5f) * 0.03f * p;
            capsule.localScale = Vector3.one * (1f + p * 0.08f) * pulse;
            glowImg.color = new Color(light.r, light.g, light.b, p * 0.8f);
            glow.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.05f, p);
            yield return null;
        }

        // 4) ระเบิด
        revealed = true;
        capsule.localRotation = Quaternion.identity;
        capsule.localScale = Vector3.one;
        Burst(rc, light, sparkCount);
        StartCoroutine(Tween(0.4f, t => flashImg.color = new Color(1f, 1f, 1f, (1f - t) * (rarity >= FishRarity.Epic ? 0.95f : 0.7f))));
        StartCoroutine(Tween(0.7f, t =>
        {
            ring.localScale = Vector3.one * Mathf.Lerp(0.2f, 3.2f, EaseOutCubic(t));
            ringImg.color = new Color(light.r, light.g, light.b, (1f - t) * 0.9f);
        }));
        StartCoroutine(Tween(0.7f, t =>
        {
            float e = EaseOutCubic(t);
            topHalf.anchoredPosition = new Vector2(Mathf.Lerp(0f, -140f, e), Mathf.Lerp(0f, 520f, e));
            topHalf.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 28f, e));
            topImg.color = new Color(1f, 1f, 1f, 1f - t * t);
        }));
        StartCoroutine(Tween(0.35f, t => bottomHalf.anchoredPosition = new Vector2(0f, -40f * Mathf.Sin(t * Mathf.PI))));
        StartCoroutine(Tween(0.5f, t =>
        {
            raysImg.color = new Color(light.r, light.g, light.b, Mathf.Lerp(0f, 0.55f, t));
            rays.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.15f, EaseOutCubic(t));
            glowImg.color = new Color(light.r, light.g, light.b, 0.8f);
            glow.localScale = Vector3.one * Mathf.Lerp(1.05f, 1.25f, t);
        }));
        if (rarity >= FishRarity.Epic) StartCoroutine(ScreenShake(rarity == FishRarity.Legendary ? 22f : 14f, 0.45f));

        // 5) ปลาเด้งออกมา
        fishRest = new Vector2(0f, 250f);
        yield return Tween(0.65f, t =>
        {
            float e = EaseOutBack(t);
            fishRt.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, e);
            fishRt.anchoredPosition = Vector2.LerpUnclamped(new Vector2(0f, 20f), fishRest, EaseOutCubic(t));
        });
        fishBobTime = 0f;

        // 6) ข้อความ + ปุ่ม
        StartCoroutine(Tween(0.4f, t => titleText.color = new Color(1f, 1f, 1f, t)));
        StartCoroutine(Tween(0.45f, t => titleText.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(t))));
        yield return new WaitForSecondsRealtime(0.2f);
        nameText.color = new Color(1f, 1f, 1f, 0f);
        Color nameColor = Color.Lerp(Color.white, rc, 0.25f);
        StartCoroutine(Tween(0.4f, t =>
        {
            nameText.color = new Color(nameColor.r, nameColor.g, nameColor.b, t);
            nameText.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(t));
            tagText.color = new Color(1f, 0.35f, 0.4f, t);
        }));
        yield return new WaitForSecondsRealtime(0.2f);
        StartCoroutine(Tween(0.35f, t => subText.color = new Color(light.r, light.g, light.b, t)));
        yield return new WaitForSecondsRealtime(0.25f);
        yield return new WaitForSecondsRealtime(0.15f);
        ready = true;
    }

    private void capsuleFadeOut()
    {
        StartCoroutine(Tween(0.5f, t => bottomImg.color = new Color(1f, 1f, 1f, 1f - t)));
    }

    private void Close()
    {
        if (!revealed || closing) return;
        closing = true;
        okButton.interactable = false;
        StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        yield return Tween(0.2f, t => group.alpha = 1f - t);
        group.blocksRaycasts = false;
        gameObject.SetActive(false);
        ClearParticles();
        Action cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    // ================================================================= อัปเดตทุกเฟรม

    private void Update()
    {
        if (!revealed)
        {
            bool pressed = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                           (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (pressed) skip = true;
        }
        if (revealed)
        {
            raysSpin += Time.unscaledDeltaTime * 12f;
            rays.localRotation = Quaternion.Euler(0f, 0f, raysSpin);

            fishBobTime += Time.unscaledDeltaTime;
            if (fishRt.localScale.x > 0.99f)
            {
                fishRt.anchoredPosition = fishRest + new Vector2(0f, Mathf.Sin(fishBobTime * 2.2f) * 14f);
                fishRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(fishBobTime * 1.6f) * 4f);
            }
        }

        UpdateBubbles();

        if (ready && !closing)
        {
            hintTime += Time.unscaledDeltaTime;
            float fade = Mathf.Clamp01(hintTime / 0.4f);
            hintText.color = new Color(1f, 1f, 1f, fade * (0.65f + 0.35f * Mathf.Sin(hintTime * 3f)));
            bool tap = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                       (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (tap && hintTime > 0.2f) Close();
        }
        else if (closing)
        {
            hintText.color = new Color(1f, 1f, 1f, 0f);
        }

        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i];
            p.age += Time.unscaledDeltaTime;
            if (p.age >= p.life)
            {
                Destroy(p.rt.gameObject);
                particles.RemoveAt(i);
                continue;
            }
            float t = p.age / p.life;
            p.vel *= 1f - Time.unscaledDeltaTime * 1.6f;
            p.rt.anchoredPosition += p.vel * Time.unscaledDeltaTime;
            p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rt.localEulerAngles.z + p.spin * Time.unscaledDeltaTime);
            float s = p.size * (t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f * 0.7f);
            p.rt.sizeDelta = new Vector2(s, s);
            Color c = p.img.color;
            c.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            p.img.color = c;
        }
    }

    // ================================================================= เอฟเฟกต์ย่อย

    private void UpdateBubbles()
    {
        RectTransform root = (RectTransform)transform;
        float halfW = root.rect.width * 0.5f, halfH = root.rect.height * 0.5f;

        bubbleTimer -= Time.unscaledDeltaTime;
        if (bubbleTimer <= 0f && group.alpha > 0.05f)
        {
            bubbleTimer = UnityEngine.Random.Range(0.3f, 0.7f);
            SpawnBubble(UnityEngine.Random.Range(-halfW, halfW), -halfH - 80f);
        }

        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            b.age += Time.unscaledDeltaTime;
            b.y += b.rise * Time.unscaledDeltaTime;
            if (b.y > halfH + 120f) { Destroy(b.rt.gameObject); bubbles.RemoveAt(i); continue; }
            b.rt.anchoredPosition = new Vector2(b.x0 + Mathf.Sin(b.age * b.freq + b.phase) * b.amp, b.y);
        }
    }

    private void SpawnBubble(float x, float y)
    {
        RectTransform rt = NewRect("Bubble", bubbleLayer);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = bubbleSprite;
        img.raycastTarget = false;
        float size = UnityEngine.Random.Range(26f, 100f);
        float a = Mathf.Lerp(0.55f, 0.25f, size / 100f) + UnityEngine.Random.Range(0f, 0.2f);
        img.color = new Color(1f, 1f, 1f, a);
        rt.sizeDelta = new Vector2(size, size);
        bubbles.Add(new Bubble
        {
            rt = rt, img = img, x0 = x, y = y, size = size, alpha = a,
            rise = UnityEngine.Random.Range(140f, 380f) * Mathf.Lerp(1.2f, 0.8f, size / 130f),
            amp = UnityEngine.Random.Range(12f, 46f), freq = UnityEngine.Random.Range(1.2f, 2.6f),
            phase = UnityEngine.Random.value * 6.28f
        });
    }

    private void Burst(Color rc, Color light, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = UnityEngine.Random.value * Mathf.PI * 2f;
            float spd = UnityEngine.Random.Range(260f, 900f);
            SpawnSpark(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd, UnityEngine.Random.Range(30f, 95f),
                UnityEngine.Random.Range(0.7f, 1.5f), UnityEngine.Random.value < 0.5f ? Color.white : light);
        }
        // ฟองอากาศพุ่งขึ้นจากแคปซูลตอนเปิด
        float baseY = -((RectTransform)transform).rect.height * 0.5f;
        for (int i = 0; i < 6; i++)
        {
            SpawnBubble(UnityEngine.Random.Range(-420f, 420f), baseY + UnityEngine.Random.Range(300f, 900f));
        }
        // เศษแสงลอยขึ้นช้าๆ รอบตัวปลา
        for (int i = 0; i < count / 2; i++)
        {
            Vector2 pos = new Vector2(UnityEngine.Random.Range(-320f, 320f), UnityEngine.Random.Range(60f, 420f));
            Particle p = SpawnSpark(new Vector2(UnityEngine.Random.Range(-30f, 30f), UnityEngine.Random.Range(40f, 140f)),
                UnityEngine.Random.Range(24f, 56f), UnityEngine.Random.Range(1.4f, 2.4f), Color.white);
            p.rt.anchoredPosition = pos;
        }
    }

    private Particle SpawnSpark(Vector2 vel, float size, float life, Color color)
    {
        RectTransform rt = NewRect("Spark", sparkLayer);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = starSprite;
        img.color = color;
        img.raycastTarget = false;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        Particle p = new Particle { rt = rt, img = img, vel = vel, life = life, size = size, spin = UnityEngine.Random.Range(-180f, 180f) };
        particles.Add(p);
        return p;
    }

    private void ClearParticles()
    {
        foreach (Bubble b in bubbles) if (b.rt != null) Destroy(b.rt.gameObject);
        bubbles.Clear();
        foreach (Particle p in particles) if (p.rt != null) Destroy(p.rt.gameObject);
        particles.Clear();
    }

    private IEnumerator ScreenShake(float amount, float duration)
    {
        RectTransform rt = (RectTransform)transform;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - t / duration;
            stage.anchoredPosition = new Vector2(UnityEngine.Random.Range(-1f, 1f) * amount * k, 120f + UnityEngine.Random.Range(-1f, 1f) * amount * k);
            yield return null;
        }
        stage.anchoredPosition = new Vector2(0f, 120f);
    }

    private static IEnumerator Tween(float duration, Action<float> apply)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            apply(Mathf.Clamp01(t / duration));
            yield return null;
        }
        apply(1f);
    }

    private static float EaseOutCubic(float t) { t = 1f - t; return 1f - t * t * t; }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private static float EaseOutBounce(float t)
    {
        const float n1 = 7.5625f, d1 = 2.75f;
        if (t < 1f / d1) return n1 * t * t;
        if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
        if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
        t -= 2.625f / d1; return n1 * t * t + 0.984375f;
    }

    // ================================================================= รูปที่สร้างด้วยโค้ด

    private static Sprite MakeSprite(Texture2D tex, Vector4 border)
    {
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    private static void EnsureSprites()
    {
        if (glowSprite != null) return;

        // แสงเรืองนุ่มๆ
        const int g = 128;
        Texture2D gt = new Texture2D(g, g, TextureFormat.RGBA32, false);
        for (int y = 0; y < g; y++)
            for (int x = 0; x < g; x++)
            {
                float r = Mathf.Sqrt(Sqr((x + 0.5f) / g * 2f - 1f) + Sqr((y + 0.5f) / g * 2f - 1f));
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                gt.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        glowSprite = MakeSprite(gt, Vector4.zero);

        // รัศมีแฉก 14 แฉก
        const int rs = 512;
        Texture2D rt = new Texture2D(rs, rs, TextureFormat.RGBA32, false);
        for (int y = 0; y < rs; y++)
            for (int x = 0; x < rs; x++)
            {
                float dx = (x + 0.5f) / rs * 2f - 1f, dy = (y + 0.5f) / rs * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 7f)), 7f);
                float a = ray * Mathf.Pow(Mathf.Clamp01(1f - r), 1.3f) * Mathf.Clamp01(r * 6f);
                rt.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        raysSprite = MakeSprite(rt, Vector4.zero);

        // ดาวประกาย 4 แฉก
        const int ss = 128;
        Texture2D st = new Texture2D(ss, ss, TextureFormat.RGBA32, false);
        for (int y = 0; y < ss; y++)
            for (int x = 0; x < ss; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / ss * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / ss * 2f - 1f);
                float s = Mathf.Sqrt(dx) + Mathf.Sqrt(dy);
                float a = Mathf.Clamp01((1f - s) * 3.2f);
                float core = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f), 2f);
                st.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(a, core)));
            }
        starSprite = MakeSprite(st, Vector4.zero);

        // ฟองอากาศ: วงบางโปร่ง + จุดสะท้อนแสง
        const int bb = 128;
        Texture2D bubt = new Texture2D(bb, bb, TextureFormat.RGBA32, false);
        for (int y = 0; y < bb; y++)
            for (int x = 0; x < bb; x++)
            {
                float dx = (x + 0.5f) / bb * 2f - 1f, dy = (y + 0.5f) / bb * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1f) { bubt.SetPixel(x, y, Color.clear); continue; }
                float rim = Mathf.Exp(-Sqr((r - 0.9f) / 0.07f)) * 0.95f;
                float fill = (1f - r) * 0.10f + Mathf.Pow(r, 4f) * 0.12f;
                float hl = Mathf.Clamp01(1f - Mathf.Sqrt(Sqr(dx + 0.38f) + Sqr(dy - 0.42f)) / 0.2f);
                float a = Mathf.Clamp01(Mathf.Max(rim, fill) + hl * 0.9f);
                bubt.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        bubbleSprite = MakeSprite(bubt, Vector4.zero);

        // วงคลื่น
        const int rg = 256;
        Texture2D gtx = new Texture2D(rg, rg, TextureFormat.RGBA32, false);
        for (int y = 0; y < rg; y++)
            for (int x = 0; x < rg; x++)
            {
                float r = Mathf.Sqrt(Sqr((x + 0.5f) / rg * 2f - 1f) + Sqr((y + 0.5f) / rg * 2f - 1f));
                float a = Mathf.Exp(-Sqr((r - 0.85f) / 0.06f));
                gtx.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        ringSprite = MakeSprite(gtx, Vector4.zero);

        // ปุ่มส้มมุมมน (9-slice)
        const int bs = 96;
        Texture2D bt = new Texture2D(bs, bs, TextureFormat.RGBA32, false);
        Color top = new Color32(0xFF, 0xA8, 0x3A, 0xFF), bottom = new Color32(0xF0, 0x5A, 0x1E, 0xFF);
        const float rad = 44f;
        for (int y = 0; y < bs; y++)
            for (int x = 0; x < bs; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, rad, bs - rad), cy = Mathf.Clamp(py, rad, bs - rad);
                float d = Mathf.Sqrt(Sqr(px - cx) + Sqr(py - cy));
                float a = Mathf.Clamp01(rad - d + 0.5f);
                float v = py / bs;
                Color c = Color.Lerp(bottom, top, v);
                if (v > 0.55f && v < 0.95f) c = Color.Lerp(c, Color.white, 0.18f * Mathf.Sin((v - 0.55f) / 0.4f * Mathf.PI));
                float edge = Mathf.Clamp01((rad - d) / 4f);
                c = Color.Lerp(new Color32(0xB8, 0x3A, 0x0E, 0xFF), c, edge);
                c.a = a;
                bt.SetPixel(x, y, c);
            }
        buttonSprite = MakeSprite(bt, new Vector4(44f, 44f, 44f, 44f));
    }

    /// แคปซูลครึ่งบน/ล่าง ย้อมตามสีความแรร์ (สร้างใหม่เมื่อสีเปลี่ยน)
    private static void EnsureCapsuleSprites(Color baseColor)
    {
        if (topSprite != null && lastCapsuleColor == baseColor) return;
        if (topSprite != null) { Destroy(topSprite.texture); Destroy(bottomSprite.texture); }
        lastCapsuleColor = baseColor;
        topSprite = MakeHalf(baseColor, true);
        bottomSprite = MakeHalf(baseColor, false);
    }

    private static Sprite MakeHalf(Color baseColor, bool dome)
    {
        const int w = 512, h = 256;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Vector3 light = new Vector3(-0.45f, 0.65f, 0.62f).normalized;
        Vector3 half = (light + new Vector3(0f, 0f, 1f)).normalized;
        Color dark = Color.Lerp(baseColor, new Color(0.05f, 0.04f, 0.2f), 0.55f);
        Color lit = Color.Lerp(baseColor, Color.white, 0.25f);

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float ex = (x + 0.5f) / w * 2f - 1f;
                // ey: 0 ที่ขอบปาก → 1 ที่ปลายโค้ง (บนสำหรับฝา / ล่างสำหรับถ้วย)
                float ey = dome ? (y + 0.5f) / h : 1f - (y + 0.5f) / h;   // ฝา: ปากอยู่ล่างสุดของรูป / ถ้วย: ปากอยู่บนสุด
                float rr = ex * ex + ey * ey;
                if (rr >= 1f) { tex.SetPixel(x, y, Color.clear); continue; }

                float nz = Mathf.Sqrt(1f - rr);
                Vector3 n = new Vector3(ex, dome ? ey : -ey, nz);
                float diff = Mathf.Max(0f, Vector3.Dot(n, light));
                float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, half)), 40f);
                Color c = Color.Lerp(dark, lit, 0.25f + 0.75f * diff);
                float rim = Mathf.Pow(1f - nz, 3f);
                c = Color.Lerp(c, Color.white, Mathf.Clamp01(rim * 0.6f + spec * 0.85f));

                float edgeA = Mathf.Clamp01((1f - Mathf.Sqrt(rr)) * 90f);   // ขอบเรียบ
                float a = (dome ? 0.82f : 0.95f) * edgeA;
                // เส้นปากแคปซูลสว่าง
                if (ey < 0.035f) { c = Color.Lerp(c, Color.white, 0.8f); a = edgeA; }
                c.a = a;
                tex.SetPixel(x, y, c);
            }
        return MakeSprite(tex, Vector4.zero);
    }

    private static float Sqr(float v) { return v * v; }
}
