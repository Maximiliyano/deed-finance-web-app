using System.Globalization;
using System.Net;
using Deed.Application.BankNotifications;
using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal static class ReminderDigestRenderer
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    private const string HeaderCell = "padding:8px 10px;border-bottom:1px solid #e0e0e0;font-size:12px;text-transform:uppercase;letter-spacing:.04em;color:#666";
    private const string BodyCell = "padding:10px;border-bottom:1px solid #eeeeee";
    private const string TotalCell = "padding:10px;font-weight:700;background:#fafafa";

    internal static string Render(ReminderDigest digest)
    {
        var sections = string.Concat(
            RenderBalance(digest),
            RenderActivity(digest),
            RenderBank(digest),
            RenderUtilityBills(digest),
            RenderDebts(digest));

        return $"""
            <h2>Your Deed Finance summary</h2>
            {sections}
            <br/>
            <p style="color:#888;font-size:12px">This is an automated reminder from Deed Finance. Choose what it includes in your profile notification settings.</p>
            """;
    }

    private static string RenderBalance(ReminderDigest digest)
    {
        if (digest.Balance is not { } balance)
        {
            return string.Empty;
        }

        var capitals = string.Concat(balance.Capitals.Select(c =>
            $"<li>{Encode(c.Name)}: {Money(c.Balance, c.Currency.ToString())}</li>"));

        return $"""
            <h3>Balance</h3>
            <p>Your total balance is <strong>{Money(balance.Total, digest.Currency.ToString())}</strong> across {balance.Capitals.Count.ToString(Culture)} capital(s).</p>
            {(balance.Capitals.Count > 0 ? $"<ul>{capitals}</ul>" : string.Empty)}
            """;
    }

    private static string RenderActivity(ReminderDigest digest)
    {
        if (digest.Activity is not { } activity)
        {
            return string.Empty;
        }

        var currency = digest.Currency.ToString();
        var net = activity.Incomes - activity.Expenses;
        var netColor = net >= 0 ? "green" : "red";
        var categories = string.Concat(activity.TopExpenses.Select(c => $"<li>{Encode(c.Name)}: {Money(c.Amount, currency)}</li>"));
        var period = $"{activity.Since.ToString("dd MMM", Culture)} – {digest.Now.ToString("dd MMM yyyy", Culture)}";

        return $"""
            <h3>Expenses &amp; incomes</h3>
            <p style="color:#888;margin:0">{period}</p>
            <p>
            Incomes: <strong style="color:green">+{Money(activity.Incomes, currency)}</strong><br/>
            Expenses: <strong style="color:red">-{Money(activity.Expenses, currency)}</strong><br/>
            Net: <strong style="color:{netColor}">{(net >= 0 ? "+" : "-")}{Money(Math.Abs(net), currency)}</strong>
            </p>
            {(activity.TopExpenses.Count > 0 ? $"<p>Biggest expense categories:</p><ul>{categories}</ul>" : string.Empty)}
            {(activity.Expenses == 0 ? "<p>No expenses were logged in this period. Don't forget to add them to keep your budget accurate.</p>" : string.Empty)}
            """;
    }

    private static string RenderBank(ReminderDigest digest)
    {
        if (digest.Bank is not { } bank)
        {
            return string.Empty;
        }

        var totals = string.Concat(bank.Totals.Select(t =>
            $"<li>{TotalLabel(t)} ({t.Count.ToString(Culture)}): <strong>{Signed(t.Direction, t.Amount, t.Currency)}</strong></li>"));

        var latest = string.Concat(bank.Latest.Select(i =>
            $"<li>{i.OccurredAt.ToString("dd MMM HH:mm", Culture)} · {i.Type.ToLabel()} <strong>{Signed(i.Direction, i.Amount, i.Currency)}</strong>"
            + $"{(string.IsNullOrWhiteSpace(i.Counterparty) ? string.Empty : $" {Encode(i.Counterparty)}")}"
            + $"{(string.IsNullOrWhiteSpace(i.Purpose) ? string.Empty : $" <span style=\"color:#888\">— {Encode(i.Purpose)}</span>")}"
            + $"{(string.IsNullOrWhiteSpace(i.AccountLabel) ? string.Empty : $" <span style=\"color:#888\">({Encode(i.AccountLabel)})</span>")}"
            + $"{(i.BalanceAfter is { } balance ? $" <span style=\"color:#888\">balance {Money(balance, i.Currency)}</span>" : string.Empty)}</li>"));

        return $"""
            <h3>Bank transactions</h3>
            <p><strong>{bank.Count.ToString(Culture)}</strong> transaction(s) in this period.</p>
            <ul>{totals}</ul>
            <p>Latest:</p>
            <ul>{latest}</ul>
            """;
    }

    private static string RenderUtilityBills(ReminderDigest digest)
    {
        if (digest.UtilityBills is not { } bills)
        {
            return string.Empty;
        }

        var overdue = bills.Items.Count(i => i.DaysLeft < 0);
        var upcoming = bills.Items.Count - overdue;

        var rows = string.Concat(bills.Items.Select(RenderUtilityBillRow));

        var totals = string.Concat(bills.Items
            .GroupBy(i => i.Currency)
            .OrderBy(g => g.Key)
            .Select(g => $"<tr><td colspan=\"2\" style=\"{TotalCell}\">Total {Encode(g.Key.ToString())}</td><td colspan=\"2\" style=\"{TotalCell};text-align:right\">{Money(g.Sum(i => i.Amount), g.Key.ToString())}</td></tr>"));

        var summary = string.Join(" · ", new[]
        {
            overdue > 0 ? $"<strong style=\"color:#c62828\">{overdue.ToString(Culture)} overdue</strong>" : null,
            upcoming > 0 ? $"<strong style=\"color:#e65100\">{upcoming.ToString(Culture)} due within {bills.ReminderDays.ToString(Culture)} days</strong>" : null
        }.OfType<string>());

        return $"""
            <h3 style="margin:24px 0 4px">Utility bills to pay</h3>
            <p style="margin:0 0 12px;color:#555">{summary}</p>
            <table role="presentation" cellpadding="0" cellspacing="0" style="width:100%;border-collapse:collapse;font-size:14px;border:1px solid #e0e0e0">
            <thead>
            <tr style="background:#f5f5f5;text-align:left">
            <th style="{HeaderCell}">Bill</th>
            <th style="{HeaderCell}">Due</th>
            <th style="{HeaderCell}">Status</th>
            <th style="{HeaderCell};text-align:right">Estimated</th>
            </tr>
            </thead>
            <tbody>{rows}{totals}</tbody>
            </table>
            <p style="margin:8px 0 0;color:#888;font-size:12px">Amounts are estimates. Pay the bill in Deed to record the real amount.</p>
            """;
    }

    private static string RenderUtilityBillRow(DigestUtilityBill bill)
    {
        var (label, color, background) = bill.DaysLeft switch
        {
            < 0 => ($"Overdue by {Days(-bill.DaysLeft)}", "#c62828", "#fdecea"),
            0 => ("Due today", "#e65100", "#fff3e0"),
            _ => ($"Due in {Days(bill.DaysLeft)}", "#e65100", "#fff3e0")
        };

        return $"""
            <tr>
            <td style="{BodyCell}"><strong>{Encode(bill.Name)}</strong></td>
            <td style="{BodyCell};white-space:nowrap">{bill.DueDate.ToString("dd MMM yyyy", Culture)}</td>
            <td style="{BodyCell}"><span style="display:inline-block;padding:2px 8px;border-radius:10px;font-size:12px;font-weight:600;color:{color};background:{background}">{label}</span></td>
            <td style="{BodyCell};text-align:right;white-space:nowrap">{Money(bill.Amount, bill.Currency.ToString())}</td>
            </tr>
            """;
    }

    private static string Days(int count)
        => $"{count.ToString(Culture)} day{(count == 1 ? string.Empty : "s")}";

    private static string RenderDebts(ReminderDigest digest)
    {
        if (digest.Debts is not { } debts)
        {
            return string.Empty;
        }

        var now = digest.Now;
        var overdue = debts.Items.Count(d => d.Deadline < now);
        var dueSoon = debts.Items.Count(d => d.Deadline >= now && d.Deadline <= now.AddDays(7));

        var lines = string.Concat(debts.Items.Select(d =>
            $"<li>{Encode(d.Item)}: {Money(d.Amount, d.Currency.ToString())}{DeadlineLabel(d.Deadline, now)}</li>"));

        return $"""
            <h3>Debts</h3>
            <p>You have <strong>{debts.Items.Count.ToString(Culture)}</strong> unpaid debt(s):</p>
            <ul>{lines}</ul>
            {(overdue > 0 ? $"<p style=\"color:red\"><strong>{overdue.ToString(Culture)} debt(s) are overdue!</strong></p>" : string.Empty)}
            {(dueSoon > 0 ? $"<p style=\"color:orange\"><strong>{dueSoon.ToString(Culture)} debt(s) are due within 7 days.</strong></p>" : string.Empty)}
            """;
    }

    private static string DeadlineLabel(
        DateTimeOffset? deadline,
        DateTimeOffset now)
    {
        if (deadline is not { } value)
        {
            return string.Empty;
        }

        var text = $" (due {value.ToString("dd MMM yyyy", Culture)})";

        if (value < now)
        {
            return $"{text} — <strong style=\"color:red\">OVERDUE</strong>";
        }

        if (value <= now.AddDays(7))
        {
            return $"{text} — <strong style=\"color:orange\">Due soon</strong>";
        }

        return text;
    }

    private static string TotalLabel(DigestBankTotal total)
    {
        if (total.Type != BankTransactionType.Transfer)
        {
            return $"{total.Type.ToLabel()}s";
        }

        var direction = total.Direction == BankTransactionDirection.Incoming ? "in" : "out";

        return $"Transfers {direction}";
    }

    private static string Signed(
        BankTransactionDirection direction,
        decimal amount,
        string currency)
        => $"{(direction == BankTransactionDirection.Incoming ? "+" : "-")}{Money(amount, currency)}";

    private static string Money(
        decimal amount,
        string currency)
        => $"{amount.ToString("N2", Culture)} {Encode(currency)}".TrimEnd();

    private static string Encode(string? value)
        => WebUtility.HtmlEncode(value ?? string.Empty);
}
