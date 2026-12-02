using UnityEngine;
using UnityEngine.EventSystems;

public class PickUpSkillActionHandler : SkillActionHandler
{
    private bool isCasting;
    private Vector3 pickupOrigin;
    private Vector2 pointerDownPosition;
    private DroppedLoot carriedLoot;
    private Villager carriedVillager;
    private bool isTrackingClick;

    public override string ActionId
    {
        get { return "pick_up"; }
    }

    public override bool IsWorldInteractionActive
    {
        get { return isCasting; }
    }

    public override bool CanActivate(string skillId)
    {
        MapManager mapManager = MapManager.Instance;
        Player player = Player.Instance;
        DroppedLootSettings settings = GameData.Instance.droppedLootSettings;
        MapSettings mapSettings = GameData.Instance.mapSettings;
        return mapManager != null
            && mapManager.GridCellSize > 0f
            && player != null
            && settings != null
            && settings.manaCostPerGridCell >= 0f
            && !float.IsNaN(settings.manaCostPerGridCell)
            && !float.IsInfinity(settings.manaCostPerGridCell)
            && mapSettings != null
            && mapSettings.clickDragThresholdPixels >= 0f
            && !float.IsNaN(mapSettings.clickDragThresholdPixels)
            && !float.IsInfinity(mapSettings.clickDragThresholdPixels);
    }

    public override void Activate(string skillId)
    {
        if (isCasting)
        {
            Cancel();
            return;
        }

        MapManager mapManager = MapManager.Instance;
        UIManager uiManager = UIManager.Instance;
        if (mapManager == null || uiManager == null)
        {
            Debug.LogError("Pick Up requires active MapManager and UIManager instances.", this);
            return;
        }

        if (mapManager.IsWorldInteractionActive)
        {
            mapManager.CancelWorldInteraction();
        }

        if (!uiManager.SetSkillCursor(skillId))
        {
            return;
        }

        isTrackingClick = false;
        isCasting = true;
    }

    public override void Cancel()
    {
        if (!isCasting && carriedLoot == null && carriedVillager == null)
        {
            return;
        }

        ReturnCarriedObjectToOrigin();
        isTrackingClick = false;
        isCasting = false;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetDefaultCursor();
        }
    }

    private void Update()
    {
        if (!isCasting)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cancel();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            pointerDownPosition = Input.mousePosition;
            isTrackingClick = !IsPointerOverUI();
        }

        bool isClickReleased = false;
        if (Input.GetMouseButtonUp(0))
        {
            MapSettings mapSettings = GameData.Instance.mapSettings;
            isClickReleased = isTrackingClick
                && mapSettings != null
                && Vector2.Distance(pointerDownPosition, Input.mousePosition)
                    <= mapSettings.clickDragThresholdPixels
                && !IsPointerOverUI();
            isTrackingClick = false;
        }

        if (carriedVillager != null)
        {
            carriedVillager.UpdatePlayerCarryAnimation(Time.deltaTime);
        }

        if (!TryGetPointerWorldPosition(out Vector3 pointerPosition))
        {
            return;
        }

        if (carriedLoot != null)
        {
            pointerPosition.z = pickupOrigin.z;
            carriedLoot.transform.position = pointerPosition;
        }
        else if (carriedVillager != null)
        {
            pointerPosition.z = pickupOrigin.z;
            carriedVillager.transform.position = pointerPosition;
        }

        if (!isClickReleased)
        {
            return;
        }

        if (carriedLoot == null && carriedVillager == null)
        {
            TryPickUp(pointerPosition);
        }
        else
        {
            TryDrop(pointerPosition);
        }
    }

    private void OnDisable()
    {
        Cancel();
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null
            && EventSystem.current.IsPointerOverGameObject();
    }

    private void TryPickUp(Vector3 pointerPosition)
    {
        Collider2D collider = Physics2D.OverlapPoint(pointerPosition);
        Villager villager = collider != null
            ? collider.GetComponentInParent<Villager>()
            : null;
        if (villager != null && villager.TryBeginPlayerCarry())
        {
            carriedVillager = villager;
            pickupOrigin = villager.transform.position;
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null
            || !mapManager.TryGetDroppedLootAtWorldPosition(
                pointerPosition,
                out DroppedLoot loot)
            || !loot.TryBeginPlayerCarry())
        {
            return;
        }

        carriedLoot = loot;
        pickupOrigin = loot.transform.position;
    }

    private void TryDrop(Vector3 destination)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null)
        {
            Debug.LogError("Pick Up lost its MapManager while an object was being carried.", this);
            Cancel();
            return;
        }

        CommunityStorage communityStorage = null;
        HouseWorkplace houseStorage = null;
        GameObject houseObject = null;
        bool isVillager = carriedVillager != null;
        if (isVillager)
        {
            if (mapManager.TryGetCommunityStorageAtWorldPosition(destination, out _)
                || mapManager.TryGetHouseAtWorldPosition(destination, out _)
                || !mapManager.IsCellAvailableForPlayerDrop(
                    destination,
                    carriedVillager,
                    null))
            {
                return;
            }
        }
        else if (mapManager.TryGetCommunityStorageAtWorldPosition(
            destination,
            out communityStorage))
        {
            if (!CanStoreInCommunityStorage(communityStorage, carriedLoot))
            {
                return;
            }
        }
        else if (mapManager.TryGetHouseAtWorldPosition(destination, out houseObject))
        {
            houseStorage = houseObject != null
                ? houseObject.GetComponent<HouseWorkplace>()
                : null;
            if (!CanStoreInHouse(houseStorage, carriedLoot))
            {
                return;
            }
        }
        else if (!mapManager.IsCellAvailableForPlayerDrop(
            destination,
            null,
            carriedLoot))
        {
            return;
        }

        if (!TrySpendMoveCost(destination, mapManager.GridCellSize))
        {
            ReturnCarriedObjectToOrigin();
            isCasting = false;
            if (UIManager.Instance != null)
            {
                UIManager.Instance.SetDefaultCursor();
            }

            return;
        }

        if (isVillager)
        {
            if (!carriedVillager.TryEndPlayerCarry(destination))
            {
                Debug.LogError("Could not place the carried villager at the selected position.", this);
                ReturnCarriedObjectToOrigin();
                return;
            }
        }
        else if (communityStorage != null)
        {
            if (!StoreInCommunityStorage(mapManager, communityStorage, carriedLoot))
            {
                Debug.LogError("Could not store carried loot in the selected community storage.", this);
                ReturnCarriedObjectToOrigin();
                return;
            }

            if (!carriedLoot.TryConsumeWhilePlayerCarried())
            {
                Debug.LogError("Could not remove stored loot from the map after transfer.", this);
                return;
            }
        }
        else if (houseStorage != null)
        {
            if (!StoreInHouse(houseStorage, carriedLoot))
            {
                Debug.LogError("Could not store carried loot in the selected house.", this);
                ReturnCarriedObjectToOrigin();
                return;
            }

            if (!carriedLoot.TryConsumeWhilePlayerCarried())
            {
                Debug.LogError("Could not remove stored loot from the map after transfer.", this);
                return;
            }
        }
        else if (!carriedLoot.TryEndPlayerCarry(destination))
        {
            Debug.LogError("Could not place the carried loot at the selected position.", this);
            ReturnCarriedObjectToOrigin();
            return;
        }

        carriedLoot = null;
        carriedVillager = null;
        isCasting = false;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetDefaultCursor();
        }
    }

    private bool TrySpendMoveCost(Vector3 destination, float gridCellSize)
    {
        DroppedLootSettings settings = GameData.Instance.droppedLootSettings;
        if (settings == null || gridCellSize <= 0f)
        {
            Debug.LogError("Pick Up requires valid mana cost and map grid settings.", this);
            return false;
        }

        double distanceInCells = Vector2.Distance(pickupOrigin, destination) / gridCellSize;
        double rawCost = System.Math.Ceiling(
            distanceInCells * settings.manaCostPerGridCell);
        if (double.IsNaN(rawCost)
            || double.IsInfinity(rawCost)
            || rawCost > int.MaxValue)
        {
            ReturnCarriedObjectToOrigin();
            isCasting = false;
            if (UIManager.Instance != null)
            {
                UIManager.Instance.SetDefaultCursor();
            }

            MessageSystem.SendSystemMessage(
                "The move requires more Mana than can be paid. The object was returned to its original position.",
                this);
            return false;
        }

        int manaCost = Mathf.Max(0, (int)rawCost);
        if (manaCost == 0)
        {
            return true;
        }

        Player player = Player.Instance;
        if (player == null
            || !player.TrySpendResourceCosts(new[]
            {
                new ResourceCost
                {
                    resourceType = ResourceType.Mana,
                    amount = manaCost
                }
            }))
        {
            int currentMana = 0;
            if (player != null)
            {
                player.TryGetResourceAmount(ResourceType.Mana, out currentMana);
            }

            ReturnCarriedObjectToOrigin();
            isCasting = false;
            if (UIManager.Instance != null)
            {
                UIManager.Instance.SetDefaultCursor();
            }

            MessageSystem.SendSystemMessage(
                "Not enough Mana to move the object. The move costs "
                + manaCost + " Mana, but only " + currentMana
                + " is available. The object was returned to its original position.",
                this);
            return false;
        }

        return true;
    }

    private static bool CanStoreInCommunityStorage(
        CommunityStorage storage,
        DroppedLoot loot)
    {
        if (storage == null || loot == null)
        {
            return false;
        }

        return loot.Type == DroppedLootType.Resource
            ? storage.CanDepositResource(loot.ResourceType, 1)
            : storage.CanDepositItem(loot.ItemType, 1);
    }

    private static bool CanStoreInHouse(HouseWorkplace storage, DroppedLoot loot)
    {
        if (storage == null || loot == null)
        {
            return false;
        }

        return loot.Type == DroppedLootType.Resource
            ? storage.CanStoreResource(loot.ResourceType, 1)
            : storage.CanStoreItem(loot.ItemType, 1);
    }

    private static bool StoreInCommunityStorage(
        MapManager mapManager,
        CommunityStorage storage,
        DroppedLoot loot)
    {
        if (loot.Type == DroppedLootType.Resource)
        {
            return mapManager.TryDepositCommunityStorage(
                storage,
                loot.ResourceType,
                1,
                out int depositedAmount)
                && depositedAmount == 1;
        }

        return mapManager.TryDepositCommunityStorageItem(storage, loot.ItemType, 1);
    }

    private static bool StoreInHouse(HouseWorkplace storage, DroppedLoot loot)
    {
        return loot.Type == DroppedLootType.Resource
            ? storage.TryStoreResource(loot.ResourceType, 1)
            : storage.TryStoreItem(loot.ItemType, 1);
    }

    private bool TryGetPointerWorldPosition(out Vector3 position)
    {
        position = Vector3.zero;
        UnityEngine.Camera mapCamera = UnityEngine.Camera.main;
        MapManager mapManager = MapManager.Instance;
        if (mapCamera == null || mapManager == null)
        {
            return false;
        }

        Ray pointerRay = mapCamera.ScreenPointToRay(Input.mousePosition);
        Plane mapPlane = new Plane(
            Vector3.forward,
            new Vector3(0f, 0f, mapManager.MapCenter.z));
        if (!mapPlane.Raycast(pointerRay, out float distance))
        {
            return false;
        }

        position = pointerRay.GetPoint(distance);
        position.z = mapManager.MapCenter.z;
        return true;
    }

    private void ReturnCarriedObjectToOrigin()
    {
        if (carriedLoot != null)
        {
            carriedLoot.TryEndPlayerCarry(pickupOrigin);
            carriedLoot = null;
        }

        if (carriedVillager != null)
        {
            carriedVillager.TryEndPlayerCarry(pickupOrigin);
            carriedVillager = null;
        }
    }
}
