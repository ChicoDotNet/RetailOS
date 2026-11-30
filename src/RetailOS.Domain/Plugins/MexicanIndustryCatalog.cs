namespace RetailOS.Domain.Plugins;

/// <summary>Stable commercial module identity; all industry modules are free.</summary>
public sealed record IndustryModule(string Id, string Name, string Category)
{
    public bool IsFree => true;
}

/// <summary>Generic master template, never a tenant SKU or stock record.</summary>
public sealed record MasterProductTemplate(string Id, string Name, string Unit)
{
    public bool IsGeneric => true;
}

public static class MexicanIndustryCatalog
{
    public static IReadOnlyList<IndustryModule> Modules { get; } =
        Array.AsReadOnly<IndustryModule>([
        new("butchery", "Carnicería", "Alimentación"),
        new("poultry", "Pollería", "Alimentación"),
        new("fish", "Pescadería", "Alimentación"),
        new("produce", "Frutería", "Alimentación"),
        new("dairy", "Cremería", "Alimentación"),
        new("grocery", "Abarrotes", "Alimentación"),
        new("bakery", "Panadería", "Alimentación"),
        new("pastry", "Pastelería", "Alimentación"),
        new("tortilla", "Tortillería", "Alimentación"),
        new("candy", "Dulcería", "Alimentación"),
        new("seeds", "Semillería", "Alimentación"),
        new("wine", "Vinatería", "Alimentación"),
        new("water", "Purificadora", "Alimentación"),
        new("icecream", "Heladería", "Alimentación"),
        new("minimarket", "Minisúper", "Comercio general"),
        new("convenience", "Conveniencia", "Comercio general"),
        new("supermarket", "Supermercado", "Comercio general"),
        new("hypermarket", "Hipermercado", "Comercio general"),
        new("warehouse-club", "Club de precio", "Comercio general"),
        new("discount", "Descuento", "Comercio general"),
        new("department-store", "Departamental", "Comercio general"),
        new("variety", "Variedades", "Comercio general"),
        new("clothing", "Ropa", "Moda"),
        new("shoes", "Zapatería", "Moda"),
        new("boutique", "Boutique", "Moda"),
        new("haberdashery", "Mercería", "Moda"),
        new("jewelry", "Joyería", "Moda"),
        new("perfume", "Perfumería", "Moda"),
        new("beauty", "Belleza", "Moda"),
        new("pharmacy", "Farmacia", "Salud"),
        new("optics", "Óptica", "Salud"),
        new("natural", "Naturista", "Salud"),
        new("orthopedics", "Ortopedia", "Salud"),
        new("hardware", "Ferretería", "Hogar"),
        new("household-hardware", "Tlapalería", "Hogar"),
        new("construction", "Materiales de construcción", "Hogar"),
        new("paint", "Pinturería", "Hogar"),
        new("furniture", "Mueblería", "Hogar"),
        new("appliances", "Electrodomésticos", "Hogar"),
        new("decor", "Decoración", "Hogar"),
        new("glass", "Vidriería", "Hogar"),
        new("cleaning", "Jarcería", "Hogar"),
        new("computing", "Computación", "Tecnología"),
        new("mobile", "Telefonía", "Tecnología"),
        new("electronics", "Electrónica", "Tecnología"),
        new("gaming", "Videojuegos", "Tecnología"),
        new("stationery", "Papelería", "Educación y entretenimiento"),
        new("books", "Librería", "Educación y entretenimiento"),
        new("toys", "Juguetería", "Educación y entretenimiento"),
        new("sports", "Deportes", "Educación y entretenimiento"),
        new("music", "Instrumentos musicales", "Educación y entretenimiento"),
        new("gifts", "Regalos", "Educación y entretenimiento"),
        new("flowers", "Florería", "Educación y entretenimiento"),
        new("party", "Fiestas", "Educación y entretenimiento"),
        new("crafts", "Artesanías", "Educación y entretenimiento"),
        new("auto-parts", "Refaccionaria", "Movilidad"),
        new("tires", "Llantera", "Movilidad"),
        new("cars", "Agencia automotriz", "Movilidad"),
        new("motorcycles", "Motocicletas", "Movilidad"),
        new("bicycles", "Bicicletas", "Movilidad"),
        new("fuel", "Gasolinera", "Movilidad"),
        new("gas", "Gasera", "Movilidad"),
        new("pets", "Mascotas", "Especializado"),
        new("vet", "Veterinaria con retail", "Especializado"),
        new("fodder", "Forrajera", "Especializado"),
        new("nursery", "Vivero", "Especializado"),
        new("uniforms", "Uniformes", "Especializado"),
        new("safety", "Seguridad industrial", "Especializado"),
        new("secondhand", "Segunda mano", "Especializado"),
        new("clearance", "Saldos", "Especializado"),
        ]);

    private static readonly (MasterProductTemplate Product, string[] Modules)[] Seeds =
    [
        (new("mx.generic.beef-steak", "Bistec de res", "kg"), ["butchery"]),
        (new("mx.generic.ground-beef", "Carne molida de res", "kg"), ["butchery"]),
        (new("mx.generic.pork-chop", "Chuleta de cerdo", "kg"), ["butchery"]),
        (new("mx.generic.pork-ribs", "Costilla de cerdo", "kg"), ["butchery"]),
        (new("mx.generic.beef-ribs", "Costilla de res", "kg"), ["butchery"]),
        (new("mx.generic.pork-loin", "Lomo de cerdo", "kg"), ["butchery"]),
        (new("mx.generic.chicken-leg", "Pierna y muslo de pollo", "kg"), ["butchery", "poultry"]),
        (new("mx.generic.milk-1l", "Leche entera 1 L", "pza"), ["dairy", "grocery"]),
        (new("mx.generic.cream", "Crema a granel", "kg"), ["dairy"]),
        (new("mx.generic.cheese-fresh", "Queso fresco", "kg"), ["dairy"]),
        (new("mx.generic.ham", "Jamón a granel", "kg"), ["dairy"]),
        (new("mx.generic.sausage", "Salchicha a granel", "kg"), ["dairy"]),
        (new("mx.generic.yogurt-1l", "Yogur natural 1 L", "pza"), ["dairy", "grocery"]),
        (new("mx.generic.rice-1kg", "Arroz 1 kg", "pza"), ["grocery"]),
        (new("mx.generic.beans-1kg", "Frijol 1 kg", "pza"), ["grocery"]),
        (new("mx.generic.sugar-1kg", "Azúcar 1 kg", "pza"), ["grocery"]),
        (new("mx.generic.oil-1l", "Aceite vegetal 1 L", "pza"), ["grocery"]),
        (new("mx.generic.salt-1kg", "Sal 1 kg", "pza"), ["grocery"]),
        (new("mx.generic.pasta-200g", "Pasta 200 g", "pza"), ["grocery"]),
        (new("mx.generic.lemon", "Limón", "kg"), ["produce"]),
        (new("mx.generic.tomato", "Jitomate", "kg"), ["produce"]),
        (new("mx.generic.onion", "Cebolla", "kg"), ["produce"]),
        (new("mx.generic.potato", "Papa", "kg"), ["produce"]),
        (new("mx.generic.banana", "Plátano", "kg"), ["produce"]),
        (new("mx.generic.apple", "Manzana", "kg"), ["produce"]),
        (new("mx.generic.carrot", "Zanahoria", "kg"), ["produce"]),
        (new("mx.generic.avocado", "Aguacate", "kg"), ["produce"]),
        (new("mx.generic.pencil-hb", "Lápiz HB", "pza"), ["stationery"]),
        (new("mx.generic.eraser", "Goma de borrar", "pza"), ["stationery"]),
        (new("mx.generic.pen-blue", "Bolígrafo azul", "pza"), ["stationery"]),
        (new("mx.generic.notebook", "Cuaderno profesional", "pza"), ["stationery"]),
        (new("mx.generic.ruler-30cm", "Regla 30 cm", "pza"), ["stationery"]),
        (new("mx.generic.sharpener", "Sacapuntas", "pza"), ["stationery"]),
    ];

    /// <summary>Returns the first enabled industry department associated with the template.</summary>
    public static string SuggestedDepartment(string templateId, IEnumerable<string> enabledModules)
    {
        var selected = new HashSet<string>(enabledModules, StringComparer.Ordinal);
        var seed = Seeds.SingleOrDefault(x => x.Product.Id == templateId);
        if (seed.Product is null) throw new ArgumentException("Unknown template.", nameof(templateId));
        var id = seed.Modules.FirstOrDefault(selected.Contains)
            ?? throw new ArgumentException("Template is not available in selected industries.", nameof(templateId));
        return Modules.Single(x => x.Id == id).Name;
    }

    /// <summary>Returns a read-only union of templates, without changing tenant data.</summary>
    public static IReadOnlyList<MasterProductTemplate> SelectProducts(IEnumerable<string> moduleIds)
    {
        ArgumentNullException.ThrowIfNull(moduleIds);
        var selection = new HashSet<string>(moduleIds, StringComparer.Ordinal);
        if (selection.Any(id => !Modules.Any(module => module.Id == id)))
            throw new ArgumentException("Unknown industry module.", nameof(moduleIds));
        return Array.AsReadOnly(Seeds
            .Where(seed => seed.Modules.Any(selection.Contains))
            .Select(seed => seed.Product)
            .DistinctBy(product => product.Id, StringComparer.Ordinal)
            .OrderBy(product => product.Id, StringComparer.Ordinal)
            .ToArray());
    }
}
