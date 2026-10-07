export interface Product {
    id: string;
    name: string;
    description: string | null;
    basePrice: number;
    categoryId: string;
    categoryName: string;
    isActive: boolean;
}

export interface ProductVariant {
    id: string;
    sku: string;
    length: string | null;
    colour: string | null;
    texture: string | null;
    price: number;
    isActive: boolean;
    stockQuantity: number;
}

export interface ProductDetail extends Product {
    variants: ProductVariant[];
}
