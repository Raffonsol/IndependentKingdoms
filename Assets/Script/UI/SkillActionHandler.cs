using UnityEngine;

public abstract class SkillActionHandler : MonoBehaviour
{
    [SerializeField] private Texture2D castingCursorImage;
    [SerializeField] private Vector2 castingCursorHotspot;

    public abstract string ActionId { get; }

    public Texture2D CastingCursorImage
    {
        get { return castingCursorImage; }
    }

    public Vector2 CastingCursorHotspot
    {
        get { return castingCursorHotspot; }
    }

    public virtual bool IsWorldInteractionActive
    {
        get { return false; }
    }

    public virtual bool CanActivate(string skillId)
    {
        return true;
    }

    public abstract void Activate(string skillId);

    public virtual void Cancel()
    {
    }

    public virtual bool TryGetManaCost(string skillId, out int manaCost)
    {
        manaCost = 0;
        return false;
    }
}
