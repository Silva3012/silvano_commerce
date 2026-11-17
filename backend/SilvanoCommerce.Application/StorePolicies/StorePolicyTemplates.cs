using System.Text;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.StorePolicies;

/// <summary>
/// Starting points for a South African online store's policies, written around POPIA (privacy), the ECT Act's 7-day
/// cooling-off right for online purchases, and the Consumer Protection Act's 6-month right to return faulty goods.
/// They are templates, not legal advice: the admin page says so, and every "[...]" is for the owner to fill in or
/// delete. Nothing is published until the owner edits and saves one.
/// </summary>
public static class StorePolicyTemplates
{
    public static string Build(StorePolicyKind kind, string storeName, StoreContactDetails contact) => kind switch
    {
        StorePolicyKind.Privacy => Privacy(storeName, contact),
        StorePolicyKind.Returns => Returns(storeName, contact),
        StorePolicyKind.Terms => Terms(storeName, contact),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>The store's contact details as lines, with a placeholder for anything not filled in yet.</summary>
    private static string ContactBlock(string storeName, StoreContactDetails contact)
    {
        var lines = new StringBuilder();
        lines.AppendLine($"- Store: {storeName}");
        lines.AppendLine($"- Email: {contact.Email ?? "[your email address]"}");
        if (contact.Phone is not null) lines.AppendLine($"- Phone: {contact.Phone}");
        if (contact.WhatsApp is not null) lines.AppendLine($"- WhatsApp: {contact.WhatsApp}");
        lines.Append($"- Address: {(contact.Address ?? "[your physical address]").Replace("\n", ", ")}");
        return lines.ToString();
    }

    private static string Privacy(string storeName, StoreContactDetails contact) => $"""
        {storeName} ("we") sells through this online store. This policy explains what personal information we collect when you shop with us, why we need it, and your rights under the Protection of Personal Information Act (POPIA).

        ## What we collect
        - Your name and email address when you place an order or create an account.
        - Your order details: what you bought, the amounts and the order status.
        - Confirmation of your payment from our payment provider. We never see or store your card details.
        - [Your delivery address and phone number, if you ask for them.]

        ## Why we use it
        - To process your order and send you order emails.
        - To run your account, if you create one.
        - To answer your questions and handle returns.
        - [To send you news and offers, only if you have agreed to receive them. You can unsubscribe at any time.]

        ## Who we share it with
        We only share what's needed with the service providers that help us run the store:
        - Silvano Commerce, the platform that hosts this store.
        - PayFast, which processes payments. [Remove if you don't take online payments.]
        - Our email provider, which sends order emails.
        - [Your courier or delivery company.]

        We don't sell your personal information.

        ## How long we keep it
        We keep order records for as long as the law requires for tax and accounting purposes [usually five years], and your account details until you ask us to delete them.

        ## Keeping it safe
        Your information is stored with our service providers, who protect it with appropriate security measures. Only the people who need it to run the store can see it.

        ## Your rights
        Under POPIA you can ask us to:
        - tell you what personal information we hold about you;
        - correct it;
        - delete it, where the law allows;
        - stop using it for marketing.

        To do any of these, contact us using the details below. If you're not happy with how we respond, you can complain to the Information Regulator (inforegulator.org.za).

        ## Contact us
        {ContactBlock(storeName, contact)}
        - Information Officer: [the person responsible for personal information, usually the owner]
        """;

    private static string Returns(string storeName, StoreContactDetails contact) => $"""
        We want you to be happy with what you buy from {storeName}. This policy explains when and how you can return an item.

        ## Changed your mind
        You can cancel an online order within 7 days of receiving it, without giving a reason (Electronic Communications and Transactions Act). Return the item unused, in its original packaging. You pay the cost of sending it back, and we refund you within 30 days of receiving your cancellation.

        [If you allow longer than 7 days, say so here.]

        ## Faulty or not as described
        If an item is faulty or not what we described, you can return it within 6 months of delivery (Consumer Protection Act). You can choose a repair, a replacement or a refund, unless the fault was caused by misuse. We pay the cost of returning faulty items.

        ## Items we can't take back
        [For example: earrings and underwear for hygiene reasons, personalised items, perishable goods, or tickets for an event on a set date. Delete this section if it doesn't apply.]

        ## How to return an item
        - Contact us first, with your order number and the reason for the return.
        - [Where to send or drop off returns.]
        - Keep proof of postage until your refund has been processed.

        ## Refunds
        Refunds go back to the payment method you used, within [7] working days of us receiving the item.

        ## Contact us
        {ContactBlock(storeName, contact)}
        """;

    private static string Terms(string storeName, StoreContactDetails contact) => $"""
        These terms apply when you buy from {storeName} through this online store. Please read them before placing an order.

        ## Who we are
        {ContactBlock(storeName, contact)}
        - [Registered business name and registration number, if you have one.]

        ## Orders
        When you place an order, you're offering to buy the items in it. We accept your order when we confirm it by email. If an item turns out to be unavailable, or a price was clearly wrong, we'll let you know and refund anything you've paid for it.

        ## Prices and payment
        Prices are in South African rand (ZAR) and [include VAT / we are not VAT registered]. The total, including any delivery cost, is shown before you pay.

        ## Delivery
        [Where you deliver, how long it takes and what it costs, or how collection works.]

        ## Returns
        See our returns and refunds policy.

        ## Your personal information
        See our privacy policy.

        ## Your rights
        Nothing in these terms limits your rights under the Consumer Protection Act or the Electronic Communications and Transactions Act.

        ## Law
        These terms are governed by the law of South Africa.
        """;
}
