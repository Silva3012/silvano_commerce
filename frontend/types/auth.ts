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
