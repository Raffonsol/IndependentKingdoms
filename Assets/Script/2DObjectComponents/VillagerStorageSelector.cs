using System.Collections.Generic;
using UnityEngine;

public class VillagerStorageSelector : MonoBehaviour
{
    private Villager villager;

    public void Initialize(Villager owner)
    {
        if (owner == null)
        {
            Debug.LogError("VillagerStorageSelector requires an owning villager.", this);
            return;
        }

        villager = owner;
    }

    public bool TrySelectStorageForDeposit(
        IReadOnlyList<VillagerResourceEntry> resourceInventory,
        IReadOnlyList<VillagerInventoryEntry> itemInventory,
        VillagerItemType? equippedItem,
        out CommunityStorage storage)
    {
        storage = null;
        if (villager == null
            || resourceInventory == null
            || itemInventory == null
            || MapManager.Instance == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        float nearestDistanceSquared = float.PositiveInfinity;
        foreach (CommunityStorage candidate in mapManager.CommunityStorages)
        {
            if (candidate == null
                || !candidate.isActiveAndEnabled
                || (candidate.GetDepositAmount(resourceInventory) <= 0
                    && (candidate.RemainingCapacity <= 0
                        || !HasDepositableItem(itemInventory, equippedItem)))
                || !mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition))
            {
                continue;
            }

            float distanceSquared =
                ((Vector2)villager.transform.position - (Vector2)entrancePosition).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                storage = candidate;
            }
        }

        return storage != null;
    }

    private static bool HasDepositableItem(
        IReadOnlyList<VillagerInventoryEntry> inventory,
        VillagerItemType? equippedItem)
    {
        foreach (VillagerInventoryEntry entry in inventory)
        {
            if (entry != null
                && entry.amount > (equippedItem == entry.itemType ? 1 : 0))
            {
                return true;
            }
        }

        return false;
    }

    public bool TrySelectStorageForWithdrawal(
        ResourceType resourceType,
        out CommunityStorage storage)
    {
        storage = null;
        if (villager == null || MapManager.Instance == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        float nearestDistanceSquared = float.PositiveInfinity;
        foreach (CommunityStorage candidate in mapManager.CommunityStorages)
        {
            if (candidate == null
                || !candidate.isActiveAndEnabled
                || candidate.GetAmount(resourceType) <= 0
                || !mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition))
            {
                continue;
            }

            float distanceSquared =
                ((Vector2)villager.transform.position - (Vector2)entrancePosition).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                storage = candidate;
            }
        }

        return storage != null;
    }

    public bool TrySelectStorageForItemWithdrawal(
        VillagerItemType itemType,
        out CommunityStorage storage)
    {
        storage = null;
        if (villager == null || MapManager.Instance == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        float nearestDistanceSquared = float.PositiveInfinity;
        foreach (CommunityStorage candidate in mapManager.CommunityStorages)
        {
            if (candidate == null
                || !candidate.isActiveAndEnabled
                || candidate.GetItemAmount(itemType) <= 0
                || !mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition)
                || !mapManager.TryFindPath(
                    villager.transform.position,
                    entrancePosition,
                    0.1f,
                    out List<Vector3> waypoints)
                || waypoints == null
                || waypoints.Count == 0)
            {
                continue;
            }

            float distanceSquared =
                ((Vector2)villager.transform.position - (Vector2)entrancePosition).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                storage = candidate;
            }
        }

        return storage != null;
    }
}
