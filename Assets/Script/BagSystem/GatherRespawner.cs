using System.Collections.Generic;
using UnityEngine;

// Natural gather points under this root grow back slowly after they are picked clean.
// Only Items that are children of the root when the scene loads take part.
// Dropped items are created elsewhere at runtime, so they never become regrowth points.
[DisallowMultipleComponent]
public sealed class GatherRespawner : MonoBehaviour
{
    [Tooltip("Seconds of game time between regrowths. Time spent in menus or the shop, which pause the game, does not count.")]
    [SerializeField, Min(1f)] private float respawnInterval = 180f;
    [Tooltip("How many picked points grow back at each interval, oldest first.")]
    [SerializeField, Min(1)] private int respawnBatch = 1;

    private readonly Dictionary<Item, int> stock = new Dictionary<Item, int>();
    private readonly List<Item> depleted = new List<Item>();
    private float nextRespawnAt;

    public float RespawnInterval => respawnInterval;
    public int RespawnBatch => respawnBatch;
    public int PointCount => stock.Count;
    public int DepletedCount => depleted.Count;

    private void Awake()
    {
        foreach (var item in GetComponentsInChildren<Item>(true))
        {
            if (item.quantity <= 0 || stock.ContainsKey(item)) continue;
            stock.Add(item, item.quantity);
            item.respawner = this;
        }
    }

    // An emptied point hides until its turn comes, instead of being destroyed.
    internal void Deplete(Item item)
    {
        if (item == null || !stock.ContainsKey(item) || depleted.Contains(item)) return;
        if (depleted.Count == 0) nextRespawnAt = Time.time + respawnInterval;
        depleted.Add(item);
        item.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (depleted.Count == 0 || Time.time < nextRespawnAt) return;
        int restored = 0;
        while (restored < respawnBatch && depleted.Count > 0)
        {
            var item = depleted[0];
            depleted.RemoveAt(0);
            if (item == null) continue;
            item.quantity = stock[item];
            item.gameObject.SetActive(true);
            restored++;
        }
        nextRespawnAt = Time.time + respawnInterval;
    }
}
