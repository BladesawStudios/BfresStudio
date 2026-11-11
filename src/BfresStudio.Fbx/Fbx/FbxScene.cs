namespace BfresStudio.Fbx;

/// <summary>One object of an FBX file: a model node, a geometry, a material, a texture, a deformer.</summary>
/// <remarks>Kind is the record it came from (Model, Geometry, Material), Name is its own name without the class suffix, and Type is the word that says which sort it is (Mesh, LimbNode, Skin, Cluster).</remarks>
internal sealed class FbxObject(long id, string kind, string name, string type, FbxNode node)
{
    public long Id { get; } = id;

    public string Kind { get; } = kind;

    public string Name { get; } = name;

    public string Type { get; } = type;

    public FbxNode Node { get; } = node;

    public FbxProperties Properties { get; } = new(node.Child("Properties70"));
}

/// <summary>An FBX file as a graph: its objects by id, how they connect, and the settings that say what its units and axes are.</summary>
/// <remarks>
/// A connection says that one object hangs from another (<c>OO</c>), or is the value of a named property of it (<c>OP</c>, how a texture is a material's diffuse colour). The order of connections is kept,
/// since the order a mesh's materials are connected in is the order the polygons' material numbers refer to.
/// </remarks>
internal sealed class FbxScene
{
    private readonly Dictionary<long, FbxObject> _objects = [];
    private readonly List<(long Child, long Parent, string? Property)> _connections = [];

    public FbxScene(FbxNode root)
    {
        Settings = new FbxProperties(root.Child("GlobalSettings")?.Child("Properties70"));

        foreach (FbxNode node in root.Child("Objects")?.Children ?? [])
        {
            if (node.Values.Count < 3 || node.Values[0] is not (long or int)) continue;
            long id = node.Long(0);
            string name = FbxNode.ObjectName(node.String(1));
            _objects[id] = new FbxObject(id, node.Name, name, node.String(2), node);
        }

        foreach (FbxNode c in root.Child("Connections")?.ChildrenNamed("C") ?? [])
            _connections.Add((c.Long(1), c.Long(2), c.String(0) == "OP" ? c.String(3) : null));
    }

    public FbxProperties Settings { get; }

    public IEnumerable<FbxObject> Objects => _objects.Values;

    public FbxObject? Get(long id) => _objects.GetValueOrDefault(id);

    // The objects that hang from this one, in the order they were connected, optionally only of one kind.
    public IEnumerable<FbxObject> ChildrenOf(long parent, string? kind = null) =>
        _connections.Where(c => c.Parent == parent && c.Property is null).Select(c => Get(c.Child)).OfType<FbxObject>().Where(o => kind is null || o.Kind == kind);

    // The objects this one hangs from.
    public IEnumerable<FbxObject> ParentsOf(long child, string? kind = null) =>
        _connections.Where(c => c.Child == child && c.Property is null).Select(c => Get(c.Parent)).OfType<FbxObject>().Where(o => kind is null || o.Kind == kind);

    // The objects that are the value of a named property of this one (the textures of a material).
    public IEnumerable<(string Property, FbxObject Object)> PropertyChildren(long parent) =>
        _connections.Where(c => c.Parent == parent && c.Property is not null).Select(c => (c.Property!, Get(c.Child))).Where(x => x.Item2 is not null).Select(x => (x.Item1, x.Item2!));

    // The model a model hangs from, or null for one at the top.
    public FbxObject? ParentModel(FbxObject model) => ParentsOf(model.Id, "Model").FirstOrDefault();
}
