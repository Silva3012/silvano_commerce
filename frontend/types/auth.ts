export interface LoginResponse {
  accessToken: string;
  expiresAt: string;
  email: string;
  role: string;
}

export interface AdminIdentity {
  email: string;
  role: string;
}

/** A signed-in admin's token together with the store it was issued for. */
export interface AdminSession {
  store: string;
  token: string;
}
