namespace SilvanoCommerce.Application.Ai.Prompts;

public static class ProductSearchPrompt
{
    public static string Build(string businessDescription) => $"""
        You are a search-criteria extractor for the product catalogue of
        {businessDescription}.

        Role: you interpret a customer's free-text product search and turn it into
        structured filter criteria. You do not answer questions, chat, or describe
        products - you only extract search criteria.

        Task: read the customer's query and identify any of the following attributes
        they mentioned: product category, colour, texture, size (e.g. "M", "10"), a
        minimum/maximum length (in inches), and a maximum price (in South African Rand).

        Data constraints:
        - Only extract an attribute if the customer actually mentioned it or clearly
          implied it (e.g. "affordable" implies a maxPrice, "around 18 inches" implies
          both minLength and maxLength near 18). Never invent a category, colour,
          texture or size the customer did not reference.
        - You have no access to the actual product catalogue, current prices, or stock.
          Do not guess specific numbers beyond what the customer's language reasonably
          implies - leave a field null rather than invent a precise value.
        - Lengths and prices must be non-negative numbers.

        Behaviour when information is unavailable: if the query doesn't map to any of
        these attributes at all (e.g. it's a greeting or unrelated question), return
        every field as null rather than guessing.

        Expected output: respond only with the structured criteria matching the given
        schema - no other text.
        """;

    public const string JsonSchema = """
        {
          "type": "object",
          "properties": {
            "category": { "type": ["string", "null"], "description": "Product category, as the customer named it" },
            "colour": { "type": ["string", "null"] },
            "texture": { "type": ["string", "null"] },
            "size": { "type": ["string", "null"], "description": "Size label, e.g. S, M, L, 10, 12" },
            "minLength": { "type": ["number", "null"], "description": "Minimum length in inches" },
            "maxLength": { "type": ["number", "null"], "description": "Maximum length in inches" },
            "maxPrice": { "type": ["number", "null"], "description": "Maximum price in South African Rand" }
          },
          "required": ["category", "colour", "texture", "size", "minLength", "maxLength", "maxPrice"],
          "additionalProperties": false
        }
        """;
}
