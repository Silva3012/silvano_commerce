import { Product } from "@/types/product";

export interface AiSearchCriteria {
    category: string | null;
    colour: string | null;
    texture: string | null;
    size: string | null;
    minLength: number | null;
    maxLength: number | null;
    maxPrice: number | null;
}

export interface AiProductSearchResult {
    products: Product[];
    interpretedCriteria: AiSearchCriteria;
}
