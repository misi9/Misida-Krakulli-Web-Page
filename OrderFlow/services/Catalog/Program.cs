var builder = WebApplication.CreateBuilder(args);
var catalog = new CatalogStore(builder.Configuration["DatabasePath"] ?? "data/catalog.db");
var app = builder.Build();

app.MapGet("/api/products", () => catalog.List());
app.MapGet("/api/products/{id:int}", (int id) =>
    catalog.Find(id) is { } product ? Results.Ok(product) : Results.NotFound());

app.MapPost("/api/products", (ProductInput input) =>
{
    if (!input.IsValid())
        return Results.BadRequest(new { message = "Inserisci un nome e un prezzo valido." });

    var product = catalog.Create(input);
    return Results.Created($"/api/products/{product.Id}", product);
});

app.MapPut("/api/products/{id:int}", (int id, ProductInput input) =>
{
    if (!input.IsValid())
        return Results.BadRequest(new { message = "Inserisci un nome e un prezzo valido." });

    return catalog.Update(id, input) ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/products/{id:int}", (int id) =>
    catalog.Delete(id) ? Results.NoContent() : Results.NotFound());

app.Run();

record Product(int Id, string Name, int PriceCents);

record ProductInput(string? Name, int PriceCents)
{
    public bool IsValid() => Name?.Trim().Length is >= 1 and <= 100
                             && PriceCents is >= 1 and <= 100_000_000;
}
