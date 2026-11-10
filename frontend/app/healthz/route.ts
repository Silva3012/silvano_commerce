// Probed by Azure Container Apps (see infra/environment.bicep). Answers whenever the Next.js server is up;
// it deliberately doesn't call the API, so an API problem doesn't get the frontend restarted too.
export const dynamic = "force-dynamic";

export function GET() {
  return Response.json({ status: "ok" });
}
