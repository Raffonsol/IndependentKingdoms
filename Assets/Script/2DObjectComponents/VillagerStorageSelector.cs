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
        out CommunityStorage storage,
        out MapManager.PathResult selectedPath)
    {
        storage = null;
        selectedPath = null;
        if (villager == null
            || resourceInventory == null
            || itemInventory == null
            || MapManager.Instance == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        List<KeyValuePair<float, CommunityStorage>> candidates =
            new List<KeyValuePair<float, CommunityStorage>>();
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

            candidates.Add(new KeyValuePair<float, CommunityStorage>(
                Vector2.Distance(villager.transform.position, entrancePosition),
                candidate));
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        CommunityStorage fallbackStorage = null;
        MapManager.PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            CommunityStorage candidate = candidates[index].Value;
            if (!mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition)
                || !mapManager.TryFindPath(
                    villager.transform.position,
                    entrancePosition,
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float straightLineDistance = Vector2.Distance(
                candidatePath.StartPosition,
                candidatePath.Destination);
            float detourRatio = straightLineDistance <= Mathf.Epsilon
                ? (candidatePath.Length <= Mathf.Epsilon ? 1f : float.PositiveInfinity)
                : candidatePath.Length / straightLineDistance;
            if (detourRatio <= GameData.Instance.mapSettings.targetPathDetourRatio)
            {
                storage = candidate;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackStorage = candidate;
                fallbackPath = candidatePath;
            }
        }

        storage = fallbackStorage;
        selectedPath = fallbackPath;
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
        out CommunityStorage storage,
        out MapManager.PathResult selectedPath)
    {
        storage = null;
        selectedPath = null;
        if (villager == null || MapManager.Instance == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        List<KeyValuePair<float, CommunityStorage>> candidates =
            new List<KeyValuePair<float, CommunityStorage>>();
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

            candidates.Add(new KeyValuePair<float, CommunityStorage>(
                Vector2.Distance(villager.transform.position, entrancePosition),
                candidate));
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        CommunityStorage fallbackStorage = null;
        MapManager.PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            CommunityStorage candidate = candidates[index].Value;
            if (!mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition)
                || !mapManager.TryFindPath(
                    villager.transform.position,
                    entrancePosition,
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float straightLineDistance = Vector2.Distance(
                candidatePath.StartPosition,
                candidatePath.Destination);
            float detourRatio = straightLineDistance <= Mathf.Epsilon
                ? (candidatePath.Length <= Mathf.Epsilon ? 1f : float.PositiveInfinity)
                : candidatePath.Length / straightLineDistance;
            if (detourRatio <= GameData.Instance.mapSettings.targetPathDetourRatio)
            {
                storage = candidate;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackStorage = candidate;
                fallbackPath = candidatePath;
            }
        }

        storage = fallbackStorage;
        selectedPath = fallbackPath;
        return storage != null;
    }

    public bool TrySelectStorageForItemWithdrawal(
        VillagerItemType itemType,
        out CommunityStorage storage,
        out MapManager.PathResult selectedPath)
    {
        storage = null;
        selectedPath = null;
        if (villager == null || MapManager.Instance == null)
        {
            return false;
        }

        MapManager mapManager = MapManager.Instance;
        List<KeyValuePair<float, CommunityStorage>> candidates =
            new List<KeyValuePair<float, CommunityStorage>>();
        foreach (CommunityStorage candidate in mapManager.CommunityStorages)
        {
            if (candidate == null
                || !candidate.isActiveAndEnabled
                || candidate.GetItemAmount(itemType) <= 0
                || !mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition))
            {
                continue;
            }

            candidates.Add(new KeyValuePair<float, CommunityStorage>(
                Vector2.Distance(villager.transform.position, entrancePosition),
                candidate));
        }

        candidates.Sort((first, second) => first.Key.CompareTo(second.Key));
        CommunityStorage fallbackStorage = null;
        MapManager.PathResult fallbackPath = null;
        float fallbackRatio = float.PositiveInfinity;
        int candidateCount = Mathf.Min(
            GameData.Instance.mapSettings.targetPathSearchCandidateLimit,
            candidates.Count);
        for (int index = 0; index < candidateCount; index++)
        {
            CommunityStorage candidate = candidates[index].Value;
            if (!mapManager.TryGetCommunityStorageEntrancePosition(
                    candidate,
                    out Vector3 entrancePosition)
                || !mapManager.TryFindPath(
                    villager.transform.position,
                    entrancePosition,
                    0.1f,
                    out MapManager.PathResult candidatePath,
                    villager.PrioritizesRoadPaths)
                || candidatePath == null
                || candidatePath.Waypoints == null
                || candidatePath.Waypoints.Count == 0)
            {
                continue;
            }

            float straightLineDistance = Vector2.Distance(
                candidatePath.StartPosition,
                candidatePath.Destination);
            float detourRatio = straightLineDistance <= Mathf.Epsilon
                ? (candidatePath.Length <= Mathf.Epsilon ? 1f : float.PositiveInfinity)
                : candidatePath.Length / straightLineDistance;
            if (detourRatio <= GameData.Instance.mapSettings.targetPathDetourRatio)
            {
                storage = candidate;
                selectedPath = candidatePath;
                return true;
            }

            if (detourRatio < fallbackRatio)
            {
                fallbackRatio = detourRatio;
                fallbackStorage = candidate;
                fallbackPath = candidatePath;
            }
        }

        storage = fallbackStorage;
        selectedPath = fallbackPath;
        return storage != null;
    }
}
