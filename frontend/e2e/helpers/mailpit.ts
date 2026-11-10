import { expect, type Page } from "@playwright/test";

// The docker-compose Mailpit catches everything the API sends; its API lets a test read the links a
// person would click.
const MAILPIT = process.env.MAILPIT_URL ?? "http://localhost:8025";

/** The link in the newest email to that address, waiting briefly for it to arrive. */
export async function latestLink(to: string): Promise<string> {
  for (let attempt = 0; attempt < 20; attempt++) {
    const search = await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`);
    const { messages } = (await search.json()) as { messages: { ID: string }[] };
    if (messages.length > 0) {
      // Newest first.
      const message = (await (await fetch(`${MAILPIT}/api/v1/message/${messages[0].ID}`)).json()) as { Text: string };
      const link = message.Text.match(/https?:\/\/\S+token=\S+/)?.[0];
      if (link) return link;
    }
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
  throw new Error(`No email with a link arrived for ${to}`);
}

/** Subjects of every email to that address, newest first, waiting briefly for at least one to arrive. */
export async function subjectsTo(to: string): Promise<string[]> {
  for (let attempt = 0; attempt < 20; attempt++) {
    const search = await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`);
    const { messages } = (await search.json()) as { messages: { Subject: string }[] };
    if (messages.length > 0) return messages.map((m) => m.Subject);
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
  return [];
}

/** Fills the shared new-password form and submits it. */
export async function setPassword(page: Page, password: string, submit: string) {
  await expect(page.getByLabel("New password")).toBeVisible();
  await page.getByLabel("New password").fill(password);
  await page.getByLabel("Confirm password").fill(password);
  await page.getByRole("button", { name: submit }).click();
}
