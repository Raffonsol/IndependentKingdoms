using UnityEngine;
using UnityEngine.EventSystems;

public class SmiteSkillActionHandler : SkillActionHandler
{
    [SerializeField] private Sprite[] animationFrames;

    private bool isCasting;
    private bool isTrackingClick;
    private bool hasWarnedAboutMissingAnimation;
    private Vector2 pointerDownPosition;

    public override string ActionId
    {
        get { return "smite"; }
    }

    public override bool IsWorldInteractionActive
    {
        get { return isCasting; }
    }

    public override bool CanActivate(string skillId)
    {
        if (isCasting)
        {
            return true;
        }

        SmiteSettings settings = GameData.Instance.smiteSettings;
        Player player = Player.Instance;
        MapManager mapManager = MapManager.Instance;
        MapSettings mapSettings = GameData.Instance.mapSettings;
        return settings != null
            && player != null
            && mapManager != null
            && mapManager.GridCellSize > 0f
            && MonsterManager.Instance != null
            && UIManager.Instance != null
            && mapSettings != null
            && mapSettings.clickDragThresholdPixels >= 0f
            && !float.IsNaN(mapSettings.clickDragThresholdPixels)
            && !float.IsInfinity(mapSettings.clickDragThresholdPixels)
            && player.TryGetResourceAmount(ResourceType.Mana, out int manaAmount)
            && manaAmount >= settings.manaCost;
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
            Debug.LogError("Smite requires active MapManager and UIManager instances.", this);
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
        if (!isCasting)
        {
            return;
        }

        isTrackingClick = false;
        isCasting = false;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetDefaultCursor();
        }
    }

    public override bool TryGetManaCost(string skillId, out int manaCost)
    {
        SmiteSettings settings = GameData.Instance.smiteSettings;
        manaCost = settings != null ? settings.manaCost : -1;
        return manaCost >= 0;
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

        if (!Input.GetMouseButtonUp(0))
        {
            return;
        }

        MapSettings mapSettings = GameData.Instance.mapSettings;
        bool isClickReleased = isTrackingClick
            && mapSettings != null
            && Vector2.Distance(pointerDownPosition, Input.mousePosition)
                <= mapSettings.clickDragThresholdPixels
            && !IsPointerOverUI();
        isTrackingClick = false;
        if (!isClickReleased || !TryGetPointerWorldPosition(out Vector3 targetPosition))
        {
            return;
        }

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null || !IsPositionInsideMap(targetPosition, mapManager))
        {
            return;
        }

        CastAt(targetPosition);
    }

    private void OnDisable()
    {
        Cancel();
    }

    private void CastAt(Vector3 targetPosition)
    {
        SmiteSettings settings = GameData.Instance.smiteSettings;
        Player player = Player.Instance;
        MonsterManager monsterManager = MonsterManager.Instance;
        MapManager mapManager = MapManager.Instance;
        if (settings == null || player == null || monsterManager == null || mapManager == null)
        {
            Debug.LogError("Smite lost required game services or settings while casting.", this);
            Cancel();
            return;
        }

        if (!player.TrySpendResourceCosts(new[]
        {
            new ResourceCost
            {
                resourceType = ResourceType.Mana,
                amount = settings.manaCost
            }
        }))
        {
            int currentMana = 0;
            player.TryGetResourceAmount(ResourceType.Mana, out currentMana);
            MessageSystem.SendSystemMessage(
                "Not enough Mana to cast Smite. It costs " + settings.manaCost
                + " Mana, but only " + currentMana + " is available.",
                this);
            Cancel();
            return;
        }

        PlayAnimation(targetPosition, settings);
        float radius = settings.areaRadiusCells * mapManager.GridCellSize;
        float radiusSquared = radius * radius;
        foreach (Monster monster in monsterManager.Monsters)
        {
            if (monster == null
                || !monster.IsAlive
                || ((Vector2)monster.transform.position - (Vector2)targetPosition).sqrMagnitude
                    > radiusSquared)
            {
                continue;
            }

            float damage = UnityEngine.Random.Range(
                settings.minimumDamage,
                settings.maximumDamage);
            monster.TakeDamage(damage);
            if (monster.IsAlive)
            {
                monster.ApplyKnockbackFrom(targetPosition, settings.knockbackCells);
            }
        }

        Cancel();
    }

    private void PlayAnimation(Vector3 targetPosition, SmiteSettings settings)
    {
        if (animationFrames == null || animationFrames.Length == 0)
        {
            if (!hasWarnedAboutMissingAnimation)
            {
                Debug.LogWarning(
                    "Smite has no animation frames assigned; its visual will play after the frame sequence is added.",
                    this);
                hasWarnedAboutMissingAnimation = true;
            }

            return;
        }

        GameObject effect = new GameObject("Smite Animation");
        effect.transform.position = targetPosition;
        effect.transform.localScale = Vector3.one * settings.animationScale;
        SpriteRenderer spriteRenderer = effect.AddComponent<SpriteRenderer>();
        spriteRenderer.sortingLayerName = "Everything";
        spriteRenderer.sortingOrder = settings.animationSortingOrder;
        SmiteAnimationPlayer animationPlayer = effect.AddComponent<SmiteAnimationPlayer>();
        animationPlayer.Play(animationFrames, settings.animationFrameDurationSeconds);
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null
            && EventSystem.current.IsPointerOverGameObject();
    }

    private static bool IsPositionInsideMap(Vector3 position, MapManager mapManager)
    {
        Vector2 mapMinimum = (Vector2)mapManager.MapCenter - mapManager.MapSize * 0.5f;
        Vector2 mapMaximum = (Vector2)mapManager.MapCenter + mapManager.MapSize * 0.5f;
        return position.x >= mapMinimum.x
            && position.x < mapMaximum.x
            && position.y >= mapMinimum.y
            && position.y < mapMaximum.y;
    }

    private static bool TryGetPointerWorldPosition(out Vector3 position)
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
}
