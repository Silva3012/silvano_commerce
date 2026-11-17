
// Server Components run this code inside the container/server process and must reach the API
// over the internal network address (e.g. "http://api:8080" in docker-compose); the browser
// runs the same source as part of the client bundle and must use the public-facing URL instead
// (NEXT_PUBLIC_* is baked in at build time, so it's the one both contexts can fall back to).
// API_BASE_URL_INTERNAL is a plain server-only env var, read fresh at runtime, never bundled
// into client JS.
const API_BASE_URL = typeof window === "undefined"
    ? (process.env.API_BASE_URL_INTERNAL ?? process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5172")
    : (process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5172");

/**
 * Every store-scoped API call names its store: the backend resolves the X-Store header to the
 * store whose data the request may see, and rejects a sign-in token from a different store.
 */
export function apiFetch<T>(store: string, path: string, init?: RequestInit): Promise<T> {
    return request<T>(path, init, { "X-Store": store });
}

/** Like apiFetch, for responses that aren't JSON (e.g. a CSV download): returns the body as text. */
export function apiFetchText(store: string, path: string, init?: RequestInit): Promise<string> {
    return request<string>(path, init, { "X-Store": store }, true);
}

/**
 * Platform-level calls that belong to no store yet (store signup and its email verification).
 * The backend serves these under /api/stores without an X-Store header.
 */
export function platformFetch<T>(path: string, init?: RequestInit): Promise<T> {
    return request<T>(path, init, {});
}

async function request<T>(path: string, init: RequestInit | undefined, scopeHeaders: Record<string, string>, asText = false): Promise<T> {
    // A FormData body (file uploads) must NOT get an explicit Content-Type - the browser sets
    // its own multipart boundary, which we'd otherwise override and break.
    const isFormData = init?.body instanceof FormData;
    const shopper = await shopperHeaders();

    const response = await fetch (`${API_BASE_URL}${path}`, {
        // Every call here is live commerce data (prices, stock, orders) - never something to
        // statically cache. This also makes Next.js treat every route calling apiFetch as
        // dynamically rendered, so page builds don't try to prerender against a backend that
        // isn't running yet (e.g. during a production Docker image build).
        cache: "no-store",
        ...init,
        headers: {
            ...(isFormData ? {} : { "Content-Type": "application/json" }),
            ...scopeHeaders,
            ...shopper,
            ...init?.headers,
        },
    });

    if (!response.ok) {
        const body = await response.text().catch(() => "");
        throw new Error(`API error ${response.status}: ${body || response.statusText}`);
    }

    // 204 No Content, or 202 Accepted with no body (e.g. forgot-password) - nothing to parse.
    const text = await response.text();
    if (asText) return text as T;
    return (text ? JSON.parse(text) : undefined) as T;
}

/**
 * When this runs on the Next.js server (Server Components, Server Actions), the API sees the frontend's
 * IP rather than the shopper's, so per-shopper rate limits would lump every shopper together. Pass the
 * shopper's IP along with a key only the frontend and API share; the API trusts the IP only with that key.
 * In the browser (checkout) the request already comes from the shopper, so nothing is added - and the
 * key, a server-only env var, never reaches the browser.
 */
async function shopperHeaders(): Promise<Record<string, string>> {
    const key = process.env.FRONTEND_PROXY_KEY;
    if (typeof window !== "undefined" || !key) return {};
    try {
        const { headers } = await import("next/headers");
        const incoming = await headers();
        // The last X-Forwarded-For entry is the one our own ingress added; earlier ones are whatever the
        // client claimed, so they can't be trusted.
        const forwarded = incoming.get("x-forwarded-for")?.split(",").map((part) => part.trim()).filter(Boolean);
        const ip = forwarded?.at(-1) ?? incoming.get("x-real-ip");
        return ip ? { "X-Client-IP": ip, "X-Frontend-Key": key } : {};
    } catch {
        // Not inside a request (e.g. during a build): there's no shopper to forward.
        return {};
    }
}
