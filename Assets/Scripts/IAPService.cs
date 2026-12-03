using System;
using UnityEngine;

/// ซื้อเหรียญผ่าน IAP
///  - ติดตั้งแพ็กเกจ In App Purchasing (com.unity.purchasing 5.x) แล้ว → ใช้ GhotiIAPStore (Unity IAP v5) จริง
///  - ยังไม่ติดตั้ง → ใน Editor/Development Build จำลองการซื้อสำเร็จ, บิลด์จริงจะแจ้งว่าร้านยังไม่พร้อม
public static class IAPService
{
    public const string Coins100 = "com.ghoti.coins100";
    public const string Coins550 = "com.ghoti.coins550";
    public const string Coins1200 = "com.ghoti.coins1200";

    public static void Buy(string productId, int coins, Action<bool, string> done)
    {
#if UNITY_PURCHASING
        GhotiIAPStore.Ensure().Buy(productId, coins, done);
#elif UNITY_EDITOR || DEVELOPMENT_BUILD
        GrantCoins(coins);
        done?.Invoke(true, $"(Mock) Received {coins} Coins");
#else
        done?.Invoke(false, "Store is not available");
#endif
    }

#if UNITY_PURCHASING && !UNITY_EDITOR
    /// เปิดร้านตั้งแต่เริ่มเกม — ถ้าครั้งก่อนจ่ายเงินแล้วแต่เกมปิด/ค้างก่อนได้เหรียญ Store จะส่งออเดอร์ค้างมาให้ HandlePending ให้เหรียญเอง
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void WarmUpStore()
    {
        GhotiIAPStore.Ensure();
    }
#endif

    public static void GrantCoins(int coins)
    {
        SaveSystem.Profile.coins += coins;
        SaveSystem.Save();
    }
}

#if UNITY_PURCHASING
/// Unity IAP v5 (StoreController) — ลำดับ: Connect → FetchProducts → PurchaseProduct → OnPurchasePending(ให้ของ) → ConfirmPurchase
/// โครงเดียวกับ IAPStore ในไกด์ไลน์ Bubble Tapper
public class GhotiIAPStore : MonoBehaviour
{
    private static GhotiIAPStore instance;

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
        store.OnProductsFetched += HandleProductsFetched;
        store.OnProductsFetchFailed += f => Debug.LogWarning("[IAP] fetch failed: " + f.FailureReason);
        store.OnPurchasePending += HandlePending;
        store.OnPurchaseFailed += f => Finish(false, "Purchase failed: " + f.FailureReason);
        store.OnPurchaseDeferred += d => Finish(false, "Waiting for approval");

        try { await store.Connect(); }
        catch (Exception e) { Debug.LogWarning("[IAP] connect error: " + e.Message); }
    }

    private void HandleConnected()
    {
        var defs = new System.Collections.Generic.List<UnityEngine.Purchasing.ProductDefinition>();
        foreach (string id in coinsById.Keys)
            defs.Add(new UnityEngine.Purchasing.ProductDefinition(id, UnityEngine.Purchasing.ProductType.Consumable));
        store.FetchProducts(defs);
    }

    private void HandleProductsFetched(System.Collections.Generic.List<UnityEngine.Purchasing.Product> products)
    {
        ready = true;
        Debug.Log("[IAP] Store ready (" + products.Count + " products)");
    }

    public void Buy(string productId, int coins, Action<bool, string> done)
    {
        if (!ready) { done?.Invoke(false, "Store not ready, please try again"); return; }
        var product = store.GetProductById(productId);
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
#endif
