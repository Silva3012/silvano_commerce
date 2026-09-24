export interface Product {
    id: string;
    name: string;
    description: string | null;
    basePrice: number;
    categoryId: string;
    categoryName: string;
    isActive: boolean;
}