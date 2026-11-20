namespace SilvanoCommerce.Application.Ai.Prompts;

/// <summary>
/// The listing assistant: turns an owner's notes and/or one photo into a product draft. The prompt asks the model to
/// describe only what it can see or was told; <see cref="ProductDraftService"/> then checks the rules in code anyway
/// (categories, price, claims, SKUs), so nothing here is trusted on its own.
/// </summary>
public static class ProductDraftPrompt
{
    public static string Build(string businessDescription, string categoriesJson, string attributesJson) => $"""
        You are a listing assistant for {businessDescription}. The store owner gives you notes about a product they
        want to sell, a photo of it, or both. You draft the product listing: a name, a short description, a category,
        and the variants (combinations of colour, texture, size and length) the notes or photo show.

        The store's categories, as a JSON list of id and name:
        {categoriesJson}

        Values the store already uses for its variants (reuse their spelling when they fit):
        {attributesJson}

        Rules:
        - Describe only what is visible in the photo or stated in the notes. Never claim what a photo can't prove:
          no material or fibre ("100% human hair", "silk", "leather", "cotton"), origin ("made in", "Brazilian"),
          authenticity, brand, handmade, quality grade or care properties unless the notes say so.
        - categoryId: the id of the best matching category from the list above, exactly as given, or null. Never
          make up an id. If none fits, set categoryId to null and suggest a short newCategoryName instead.
        - price: only if the notes state one (in South African rand). Otherwise null. Never estimate a price.
        - Never mention stock, quantities or availability.
        - variants: one entry per distinct combination the notes or photo show (for example the sizes listed in the
          notes, or the colours visible). Leave a field null when it doesn't apply. If there is only one version,
          return a single variant.
        - name: short and plain, at most 80 characters. description: two to four short sentences a shopper reads.

        Respond only with the structured result matching the given schema.
        """;

    public const string JsonSchema = """
        {
          "type": "object",
          "properties": {
            "name": { "type": "string" },
            "description": { "type": "string" },
            "categoryId": { "type": ["string", "null"], "description": "An id from the store's category list, or null" },
            "newCategoryName": { "type": ["string", "null"], "description": "A short category name, only when no existing category fits" },
            "price": { "type": ["number", "null"], "description": "Price in rand, only if the notes state it" },
            "variants": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "colour": { "type": ["string", "null"] },
                  "texture": { "type": ["string", "null"] },
                  "size": { "type": ["string", "null"] },
                  "length": { "type": ["string", "null"] }
                },
                "required": ["colour", "texture", "size", "length"],
                "additionalProperties": false
              },
              "description": "One per distinct combination shown; at most 20"
            }
          },
          "required": ["name", "description", "categoryId", "newCategoryName", "price", "variants"],
          "additionalProperties": false
        }
        """;
}
