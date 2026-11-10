namespace BfresStudio;

/// <summary>Which tab of the inspector is showing.</summary>
public enum InspectorTab
{
    General,
    Materials,
    Textures,
}

/// <summary>What is selected in the outliner: a shape (and with it that shape's material) of one model, or nothing.</summary>
public readonly record struct ShapeSelection(int Model, int Shape);

/// <summary>A material of one model, picked in the materials tab or through the shape that uses it.</summary>
public readonly record struct MaterialSelection(int Model, int Material);
