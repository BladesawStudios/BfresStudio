namespace BfresStudio;

/// <summary>Where a material picked from the game is to go: which model of the open file, and either an object there under a name or the place of one of its materials.</summary>
/// <remarks>
/// Asked to replace (<see cref="Replace"/>), it stays on a material; asked to add (<see cref="Add"/>), the name typed decides, since one the model already has asks to replace that material.
/// <see cref="Settle"/> brings the choices back inside the document, which an undo may have changed under them, and gives the <see cref="MaterialPlacement"/> they make.
/// </remarks>
public sealed class MaterialDestination
{
    public int Model { get; private set; }

    // The position of the object a material that is added goes on.
    public int Target { get; set; } = -1;

    // The position of the material that was asked to be replaced, or -1.
    public int Replacing { get; private set; } = -1;

    // Whether what is chosen puts the material in another's place.
    public bool Replaces { get; private set; }

    // The name typed for the material; a field so that a text box writes into it.
    public string Name = "";

    public void Add(int model)
    {
        (Model, Target, Replacing, Name) = (model, -1, -1, "");
        Replaces = false;
    }

    public void Replace(int model, int material)
    {
        Add(model);
        Replacing = material;
        Replaces = true;
    }

    // Another model has its own objects and materials, so what was chosen among them starts over.
    public void Move(int model)
    {
        (Model, Target, Name) = (model, -1, "");
        if (Replacing >= 0) Replacing = 0;
    }

    public ModelData In(ModelDocument document) => document.Models[Model];

    // The object chosen is the first selected one of the model until another is picked.
    public MaterialPlacement Settle(ModelDocument document, IReadOnlyCollection<ShapeSelection> selected)
    {
        if ((uint)Model >= (uint)document.Models.Count) Model = 0;
        ModelData chosen = In(document);
        if (Target < 0 || Target >= chosen.Shapes.Count)
            Target = selected.Count > 0 && selected.First() is { } first && first.Model == Model && first.Shape < chosen.Shapes.Count ? first.Shape : 0;
        if (Replacing >= chosen.Materials.Count) Replacing = -1;
        MaterialPlacement meant = Placement(document);
        Replaces = meant.Replaces;
        return meant;
    }

    public MaterialPlacement Placement(ModelDocument document) => Placement(document, Name);

    // Picks which material is replaced: the choice itself when replacing was asked for, and otherwise the typed name, which then follows.
    public void ChooseReplaced(ModelDocument document, int material)
    {
        if (Replacing >= 0) Replacing = material;
        else Name = In(document).Materials[material].Name;
    }

    // A name that asks to replace a material is kept while materials are browsed for it; a name for a new one follows the pick.
    public void Browse(ModelDocument document)
    {
        if (MaterialPlacement.IndexOf(In(document), Name.Trim()) < 0) Name = "";
    }

    // Names a material that is to be added and has no name yet after the one picked.
    public void Suggest(ModelDocument document, string stem)
    {
        if (Replacing < 0 && Name.Length == 0) Name = FreeName(In(document), stem);
    }

    public ModelEdit Edit(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry)
    {
        string name = Name.Trim().Length > 0 ? Name : FreeName(In(document), entry.Name);
        return Placement(document, name).Edit(catalogue.FileOf(entry), entry.Key, catalogue.Kinds[entry.Kind]);
    }

    // A picture of a copy of the open model with the material put in it as the edit would; one that is added goes by a name nothing else has.
    public CataloguePreviewRequest OnModel(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry, string file)
    {
        MaterialPlacement placement = Placement(document);
        MaterialPlacement shown = placement.Replaces ? placement : MaterialPlacement.OnObject(In(document), Model, Target, CataloguePreviewRequest.AddedName);
        string seen = shown.Replaces ? In(document).Materials[shown.Replaced].Name : CataloguePreviewRequest.AddedName;
        string key = $"object|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(document)}|{Model}|{Replacing}|{shown.Replaced}|{Target}|{file}|{entry.Key}";
        return new(key, file, seen, document, shown.Edit(catalogue.FileOf(entry), entry.Key, catalogue.Kinds[entry.Kind]), Model);
    }

    // The material's name with a number, taken until nothing in the model has it.
    public static string FreeName(ModelData model, string stem)
    {
        HashSet<string> taken = [.. model.Materials.Select(m => m.Name)];
        if (!taken.Contains(stem)) return stem;
        for (int n = 1; ; n++)
        {
            string name = $"{stem}_{n}";
            if (!taken.Contains(name)) return name;
        }
    }

    private MaterialPlacement Placement(ModelDocument document, string name) =>
        Replacing >= 0 ? MaterialPlacement.InPlaceOf(In(document), Model, Replacing) : MaterialPlacement.OnObject(In(document), Model, Target, name);
}
