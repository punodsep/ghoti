using System;
using System.Threading.Tasks;
using Unity.Services.Core;
using UnityEngine;

/// ซื้อเหรียญผ่าน Unity IAP 5 (StoreController) — ไม่มีการจำลองการซื้อ
///  - ใน Editor: Unity ใช้ Fake Store ของตัวเอง (ไม่เสียเงินจริง ไม่ต้องมีบัญชี Google Play)
///  - บน Android: ใช้ Google Play (ต้องสร้างสินค้าใน Play Console ด้วย ID เดียวกัน)
///  - ถ้า Store เชื่อมต่อไม่ได้ จะแจ้งว่า "Store not ready" ตามจริง
public static class IAPService
{
    public const string Coins100 = "com.ghoti.coins100";
    public const string Coins550 = "com.ghoti.coins550";
    public const string Coins1200 = "com.ghoti.coins1200";

    public static void Buy(string productId, int coins, Action<bool, string> done)
    {
        GhotiIAPStore.Ensure().Buy(productId, coins, done);
    }

    /// เปิดร้านตั้งแต่เริ่มเกม — ถ้าครั้งก่อนจ่ายเงินแล้วแต่เกมปิด/ค้างก่อนได้เหรียญ Store จะส่งออเดอร์ค้างมาให้ HandlePending ให้เหรียญเอง
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void WarmUpStore()
    {
        GhotiIAPStore.Ensure();
    }

    public static void GrantCoins(int coins)
    {
        SaveSystem.Profile.coins += coins;
        SaveSystem.Save();
    }
}

/// Unity IAP v5 (StoreController) — ลำดับ: Connect → FetchProducts → PurchaseProduct → OnPurchasePending(ให้ของ) → ConfirmPurchase
/// โครงเดียวกับ IAPStore ในไกด์ไลน์ Bubble Tapper
public class GhotiIAPStore : MonoBehaviour
{
    private static GhotiIAPStore instance;

    /// ปิด Domain Reload ตอนกด Play → ล้าง instance เก่าที่ค้างจากรอบก่อน
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private UnityEngine.Purchasing.StoreController store;
    private bool ready;
    private readonly System.Collections.Generic.Dictionary<string, int> coinsById =
        new System.Collections.Generic.Dictionary<string, int>
        {
            { IAPService.Coins100, 100 }, { IAPService.Coins550, 550 }, { IAPService.Coins1200, 1200 }
        };
    private Action<bool, string> pendingDone;

    public static GhotiIAPStore Ensure()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("GhotiIAPStore");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GhotiIAPStore>();
        return instance;
    }

    private async void Awake()
    {
        store = UnityEngine.Purchasing.UnityIAPServices.StoreController();

        // ต้อง subscribe event ทั้งหมดก่อน Connect()
        store.OnStoreConnected += HandleConnected;
        store.OnStoreDisconnected += HandleDisconnected;
        store.OnProductsFetched += HandleProductsFetched;
        store.OnProductsFetchFailed += HandleFetchFailed;
        store.OnPurchasePending += HandlePending;
        store.OnPurchaseFailed += HandleFailed;
        store.OnPurchaseDeferred += HandleDeferred;

        // Remote Catalog ต้องมี Unity Services + ล็อกอิน (Authentication) — ใช้ตัวเดียวกับ Leaderboard
        try { await UgsLeaderboard.EnsureSignedIn(); }
        catch (Exception e) { Debug.LogWarning("[IAP] Unity Services/sign-in error: " + e.Message); }

        try { await store.Connect(); }
        catch (Exception e) { Debug.LogWarning("[IAP] connect error: " + e.Message); }
    }

    private void HandleDisconnected(UnityEngine.Purchasing.StoreConnectionFailureDescription d)
    {
        ready = false;
        Debug.LogWarning("[IAP] Store disconnected: " + d.Message);
    }

    private void HandleFetchFailed(UnityEngine.Purchasing.ProductFetchFailed f) { Debug.LogWarning("[IAP] fetch failed: " + f.FailureReason); }
    private void HandleFailed(UnityEngine.Purchasing.FailedOrder f) { Finish(false, "Purchase failed: " + f.FailureReason); }
    private void HandleDeferred(UnityEngine.Purchasing.DeferredOrder d) { Finish(false, "Waiting for approval"); }

    // StoreController เป็นตัวแชร์ — ต้องเลิก subscribe ทุกครั้ง ไม่งั้นรอบ Play ถัดไปจะรับ event ซ้ำ (แจกเหรียญซ้ำ)
    private void OnDestroy()
    {
        if (store == null) return;
        store.OnStoreConnected -= HandleConnected;
        store.OnStoreDisconnected -= HandleDisconnected;
        store.OnProductsFetched -= HandleProductsFetched;
        store.OnProductsFetchFailed -= HandleFetchFailed;
        store.OnPurchasePending -= HandlePending;
        store.OnPurchaseFailed -= HandleFailed;
        store.OnPurchaseDeferred -= HandleDeferred;
        if (instance == this) instance = null;
    }

    private async void HandleConnected()
    {
        store.FetchProducts(await LoadDefinitions());
    }

    /// ดึงรายการสินค้าจาก Remote Catalog บน Unity Dashboard (catalog/coins100 ฯลฯ — uSKU = com.ghoti.coinsXXX)
    /// ถ้าดึงไม่ได้ → ใช้รายการในโค้ดแทน และเตือนใน Console ให้รู้ว่าไม่ได้ใช้ Cloud
    private async System.Threading.Tasks.Task<System.Collections.Generic.List<UnityEngine.Purchasing.ProductDefinition>> LoadDefinitions()
    {
        try
        {
            var provider = new UnityEngine.Purchasing.RemoteCatalogProvider();
            var result = await provider.FetchRemoteCatalog();
            if (result.Success)
            {
                var list = provider.GetProducts(UnityEngine.Purchasing.UnityIAPServices.GetDefaultStore());
                list.RemoveAll(d => !coinsById.ContainsKey(d.id));   // เอาเฉพาะแพ็กเหรียญของเรา (ตัด catalog/Test ฯลฯ)
                if (list.Count > 0)
                {
                    Debug.Log("[IAP] Cloud catalog loaded: " + list.Count + " products");
                    return list;
                }
                Debug.LogWarning("[IAP] Cloud catalog has none of our products (check uSKU = com.ghoti.coinsXXX) → ใช้รายการในโค้ดแทน");
            }
            else
            {
                Debug.LogWarning("[IAP] Cloud catalog failed: " + (result.Exception != null ? result.Exception.Message : "unknown") + " → ใช้รายการในโค้ดแทน");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[IAP] Cloud catalog error: " + e.Message + " → ใช้รายการในโค้ดแทน");
        }

        var defs = new System.Collections.Generic.List<UnityEngine.Purchasing.ProductDefinition>();
        foreach (string id in coinsById.Keys)
            defs.Add(new UnityEngine.Purchasing.ProductDefinition(id, UnityEngine.Purchasing.ProductType.Consumable));
        return defs;
    }

    private void HandleProductsFetched(System.Collections.Generic.List<UnityEngine.Purchasing.Product> products)
    {
        ready = true;
        Debug.Log("[IAP] Store ready (" + products.Count + " products)");
    }

    public void Buy(string productId, int coins, Action<bool, string> done)
    {
        if (!ready) { done?.Invoke(false, "Store not ready, please try again"); return; }
        UnityEngine.Purchasing.Product product = null;
        foreach (var p in store.GetProducts())
            if (p.definition != null && p.definition.id == productId) { product = p; break; }
        if (product == null) { done?.Invoke(false, "Product not found"); return; }

        pendingDone = done;
        store.PurchaseProduct(product);
    }

    private void HandlePending(UnityEngine.Purchasing.PendingOrder order)
    {
        int total = 0;
        foreach (var item in order.CartOrdered.Items())
        {
            if (item.Product != null && coinsById.TryGetValue(item.Product.definition.id, out int c)) total += c;
        }

        if (total > 0) IAPService.GrantCoins(total);
        store.ConfirmPurchase(order);   // ต้อง Confirm เสมอ ไม่งั้น Store จะส่งรายการเดิมมาอีก
        Finish(true, $"Received {total} Coins");
    }

    private void Finish(bool ok, string message)
    {
        Action<bool, string> cb = pendingDone;
        pendingDone = null;
        cb?.Invoke(ok, message);
    }
}
