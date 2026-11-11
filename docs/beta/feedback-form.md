# Beta feedback form (Google Forms)

The questions for the beta feedback form, ready to copy into Google Forms. Testers reach the form from
the **Give feedback** links in the beta banner and on the tester guide (`/beta`).

## Creating the form

1. Go to https://forms.google.com and start a **blank form**.
2. Title: **Silvano Commerce beta feedback**.
   Description: *Thanks for testing! Tell us what worked, what didn't, and what's missing for your
   business. It takes about 5 minutes.*
3. Add the questions below, in order, with the type and "required" setting shown.
4. Optional, under **Settings → Responses**: turn on **Collect email addresses** if you want to follow
   up, and link the form to a Google Sheet (**Responses → Link to Sheets**) to sort feedback easily.
5. Click **Publish** (top right) and confirm, so people outside your account can open it. Then click
   the **link icon** next to **Published** ("Copy responder link"). If it isn't there, use **Share →
   Responders**, make sure it says **Anyone with the link**, and click **Copy responder link**. The link
   looks like `https://docs.google.com/forms/d/e/.../viewform`, or `https://forms.gle/...` if
   shortened. Don't use the editor link ending in `/edit`: testers can't open that one.
6. Give that link to Claude (or set it yourself, see below), and the feedback buttons appear on
   staging after the next deploy.

## Questions

| # | Question | Type | Required | Options / notes |
|---|---|---|---|---|
| 1 | What kind of business do you run (or would you use this for)? | Short answer | Yes | e.g. "clothing boutique", "bakery", "hair and beauty" |
| 2 | What did you try? | Checkboxes | Yes | Browsed the demo store · Created my own store · Changed store settings · Added products and photos · Placed a test order · Took a test payment (PayFast sandbox) · Used AI search · Used the AI assistant (admin) · Invited a team member · Created a customer account · Other |
| 2a | Which payment gateway does your business use, or would use? | Checkboxes | No | PayFast · Ozow · Yoco · Peach Payments · Paystack · iKhokha · None yet · Other. Decides which gateway is supported after PayFast (ADR-016) |
| 3 | Overall, how easy was it to set up your store? | Linear scale 1–5 | Yes | 1 = Very hard, 5 = Very easy |
| 4 | What worked well? | Paragraph | No | |
| 5 | What didn't work, or confused you? | Paragraph | No | Help text: *What were you trying to do, what happened, and what did you expect? The page address helps.* |
| 6 | Did the AI features (search, suggestions, assistant) give useful results? | Multiple choice | No | Yes, useful · Sometimes · Not really · Didn't try them |
| 7 | What's missing that your business would need? | Paragraph | No | |
| 8 | What's the one thing that would stop you using this for your shop today? | Paragraph | No | |
| 9 | Which device and browser did you use? | Short answer | No | e.g. "iPhone, Safari" or "Windows laptop, Chrome" |
| 10 | Can we contact you about your feedback? | Multiple choice | Yes | Yes · No |
| 11 | If yes, your name and email or phone number | Short answer | No | |

Screenshots: Google Forms' **File upload** question type requires testers to sign in to Google, so it's
left out. Testers can describe the problem in question 5, and you can ask for a screenshot when you
follow up.

## Setting the link

The app reads the link from `FEEDBACK_URL`. On staging it comes from a GitHub variable, used by the
deploy workflow:

```bash
gh variable set FEEDBACK_URL --body 'https://forms.gle/...'
```

The next deploy to staging (any merge to `develop`) picks it up. Until it's set, the feedback buttons
are hidden and the rest of the beta banner and tester guide still show.
