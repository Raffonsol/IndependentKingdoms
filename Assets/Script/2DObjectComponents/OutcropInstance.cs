using System.Collections.Generic;
using UnityEngine;

public class OutcropInstance : MonoBehaviour
{
    private sealed class ResourceTransformState
    {
        public ResourceObject resourceObject;
        public Vector3 localPosition;
        public Vector3 localScale;
    }

    private readonly List<ResourceObject> resourceObjects = new List<ResourceObject>();
    private readonly List<ResourceTransformState> resourceTransformStates =
        new List<ResourceTransformState>();
    private readonly Dictionary<ResourceObject, string> resourceObjectPaths =
        new Dictionary<ResourceObject, string>();

    public OutcropDefinition Definition { get; private set; }
    // Effective scale of the child resources, retained in saves as the old root scale.
    public Vector3 ResourceScale { get; private set; }

    public string DefinitionId
    {
        get { return Definition != null ? Definition.id : null; }
    }

    public bool Initialize(OutcropDefinition definition)
    {
        if (definition == null
            || string.IsNullOrWhiteSpace(definition.id)
            || definition.spawnSettings == null
            || definition.resourceObjects == null
            || definition.resourceObjects.Length == 0)
        {
            Debug.LogError("Cannot initialize an outcrop without a valid definition.", this);
            return false;
        }

        Definition = definition;
        transform.localScale = Vector3.one;
        resourceObjects.Clear();
        resourceTransformStates.Clear();
        resourceObjectPaths.Clear();
        foreach (OutcropResourceObjectDefinition childDefinition in definition.resourceObjects)
        {
            Transform childTransform = childDefinition != null
                ? transform.Find(childDefinition.hierarchyPath)
                : null;
            ResourceObject resourceObject = childTransform != null
                ? childTransform.GetComponent<ResourceObject>()
                : null;
            if (resourceObject == null
                || !resourceObject.Initialize(
                    childDefinition.resourceObjectDefinition,
                    0,
                    0f,
                    childDefinition.visualSprite))
            {
                Debug.LogError(
                    "Outcrop '" + definition.id + "' could not initialize child '"
                    + (childDefinition != null ? childDefinition.hierarchyPath : "")
                    + "'.",
                    this);
                return false;
            }

            resourceObject.SetOutcropOwner(this, childDefinition.hierarchyPath);
            resourceObjects.Add(resourceObject);
            resourceTransformStates.Add(new ResourceTransformState
            {
                resourceObject = resourceObject,
                localPosition = resourceObject.transform.localPosition,
                localScale = resourceObject.transform.localScale
            });
            resourceObjectPaths.Add(resourceObject, childDefinition.hierarchyPath);
        }

        return SetResourceScale(new Vector3(
            definition.spawnSettings.baseResourceScale.x,
            definition.spawnSettings.baseResourceScale.y,
            1f));
    }

    public ResourceObject[] GetResourceObjects()
    {
        return resourceObjects.ToArray();
    }

    public bool RefreshGroundShadows()
    {
        bool refreshedAll = true;
        foreach (ResourceObject resourceObject in resourceObjects)
        {
            if (resourceObject != null
                && !resourceObject.RefreshGroundShadow())
            {
                refreshedAll = false;
            }
        }

        return refreshedAll;
    }

    public bool SetResourceScale(Vector3 scale)
    {
        if (!IsFinitePositive(scale.x)
            || !IsFinitePositive(scale.y)
            || !IsFinitePositive(scale.z))
        {
            Debug.LogError("Outcrop resource scale must be finite and positive.", this);
            return false;
        }

        foreach (ResourceTransformState state in resourceTransformStates)
        {
            if (state.resourceObject == null)
            {
                continue;
            }

            Transform resourceTransform = state.resourceObject.transform;
            resourceTransform.localPosition = Vector3.Scale(state.localPosition, scale);
            resourceTransform.localScale = Vector3.Scale(state.localScale, scale);
        }

        ResourceScale = scale;
        return RefreshGroundShadows();
    }

    public bool TryGetResourceObjectPath(ResourceObject resourceObject, out string hierarchyPath)
    {
        return resourceObjectPaths.TryGetValue(resourceObject, out hierarchyPath);
    }

    public bool TryGetResourceObject(
        string hierarchyPath,
        out ResourceObject resourceObject)
    {
        foreach (KeyValuePair<ResourceObject, string> entry in resourceObjectPaths)
        {
            if (string.Equals(entry.Value, hierarchyPath, System.StringComparison.Ordinal))
            {
                resourceObject = entry.Key;
                return true;
            }
        }

        resourceObject = null;
        return false;
    }

    internal bool RemoveResourceObject(ResourceObject resourceObject)
    {
        if (!resourceObjectPaths.Remove(resourceObject))
        {
            return false;
        }

        resourceObjects.Remove(resourceObject);
        return resourceObjects.Count == 0;
    }

    private static bool IsFinitePositive(float value)
    {
        return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
