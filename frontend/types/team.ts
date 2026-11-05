export interface TeamMember {
  id: string;
  email: string;
  role: "Owner" | "Staff";
  /** "Invited" until they accept and set a password. */
  status: "Active" | "Invited";
  createdAt: string;
}
