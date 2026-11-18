import type { ProductDrop } from "./drop";

export interface Product {
    id: string;
    name: string;
    description: string | null;
    basePrice: number;
    categoryId: string;
    categoryName: string;
    isActive: boolean;
    imageUrl: string | null;
    isAvailable: boolean;
    /** The drop it's part of, if any. */
    dropId?: string | null;
}

export interface ProductFilters {
    category?: string;
    colour?: string;
    texture?: string;
    size?: string;
    minLength?: number;
    maxLength?: number;
}

export interface ProductVariant {
    id: string;
    sku: string;
    length: string | null;
    colour: string | null;
    texture: string | null;
    size: string | null;
    price: number;
    isActive: boolean;
    stockQuantity: number;
}

export interface ProductDetail extends Product {
    variants: ProductVariant[];
    drop?: ProductDrop | null;
}
