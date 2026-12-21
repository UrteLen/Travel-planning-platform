using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TravelPlanner.Extensions;
using TravelPlanner.Reports;

namespace TravelPlanner.Service;

public class PDFExportService : IPDFExportService
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    public byte[] ExportToPdf(TripSummary summary)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(style => style.FontSize(11));

                page.Content().Column(column =>
                {
                    column.Spacing(25);
                    column.Item().Element(content => ComposeHeader(content, summary));
                    column.Item().Element(content => ComposeTotals(content, summary));
                    column.Item().Element(content => ComposeSchedule(content, summary));
                    column.Item().Element(content => ComposeItinerary(content, summary));
                    column.Item().Element(content => ComposeActivities(content, summary));
                    column.Item().Element(content => ComposeBudget(content, summary));
                    column.Item().Element(content => ComposeExpenses(content, summary));
                    column.Item().Element(content => ComposeBalances(content, summary));
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(9).FontColor(Colors.Grey.Darken1));
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        });

        return document.GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            column.Spacing(5);
            column.Item().Text("Trip Summary").FontSize(22).Bold();

            var title = string.Join(" · ",
                new[] { summary.TripName, summary.Destination }.Where(part => !string.IsNullOrWhiteSpace(part)));
            if (title.Length > 0)
            {
                column.Item().Text(title).FontSize(13).SemiBold();
            }

            if (summary.StartDate is { } start && summary.EndDate is { } end)
            {
                column.Item()
                    .Text($"{start.ToString("d MMM yyyy", English)} – {end.ToString("d MMM yyyy", English)}")
                    .FontColor(Colors.Grey.Darken1);
            }

            if (summary.Participants is { Count: > 0 })
            {
                column.Item()
                    .Text($"Travellers: {string.Join(", ", summary.Participants)}")
                    .FontColor(Colors.Grey.Darken1);
            }

            column.Item().PaddingTop(10).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
        });
    }

    private static void ComposeTotals(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Overview");
            column.Item().Element(line => TotalRow(line, "Planned budget", summary.TotalPlannedBudget));
            column.Item().Element(line => TotalRow(line, "Actual spend", summary.TotalActualSpend));
            column.Item().Element(line => TotalRow(line, "Cost per person", summary.CostPerPerson));
        });
    }

    private static void TotalRow(IContainer container, string label, decimal amount)
    {
        container.Element(BodyCell).Row(row =>
        {
            row.RelativeItem().Text(label);
            row.ConstantItem(120).AlignRight().Text(amount.ToCurrencyString()).SemiBold();
        });
    }

    private static void ComposeSchedule(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Schedule");

            if (summary.Schedule is not { Count: > 0 })
            {
                column.Item().Text("Nothing has been scheduled in the calendar yet.").FontColor(Colors.Grey.Darken1);
                return;
            }

            foreach (var day in summary.Schedule.OrderBy(entry => entry.Start).GroupBy(entry => entry.Start.Date))
            {
                column.Item().PaddingTop(8).PaddingBottom(4)
                    .Text(day.Key.ToString("dddd, d MMMM yyyy", English)).SemiBold();

                foreach (var item in day)
                {
                    column.Item().Element(BodyCell).Row(row =>
                    {
                        row.ConstantItem(100).Text($"{item.Start:HH:mm} – {item.End:HH:mm}");
                        row.RelativeItem().Column(details =>
                        {
                            details.Spacing(2);
                            details.Item().Text(item.Name);
                            details.Item()
                                .Text($"{item.Category} · Getting there: {item.TravelMode}")
                                .FontSize(9)
                                .FontColor(Colors.Grey.Darken1);
                        });
                    });
                }
            }
        });
    }

    private static void ComposeItinerary(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Suggested route");

            if (summary.Itinerary is not { Count: > 0 })
            {
                column.Item().Text("No route has been generated yet.").FontColor(Colors.Grey.Darken1);
                return;
            }

            foreach (var day in summary.Itinerary.Order().GroupBy(visit => visit.ArrivalTime.Date))
            {
                column.Item().PaddingTop(8).PaddingBottom(4)
                    .Text(day.Key.ToString("dddd, d MMMM yyyy", English)).SemiBold();

                foreach (var visit in day)
                {
                    column.Item().Element(BodyCell).Row(row =>
                    {
                        row.ConstantItem(100).Text($"{visit.ArrivalTime:HH:mm} – {visit.DepartureTime:HH:mm}");
                        row.RelativeItem().Text(visit.Place.Name);
                    });
                }
            }
        });
    }

    private static void ComposeActivities(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Things to do");

            if (summary.Activities is not { Count: > 0 })
            {
                column.Item().Text("No activities have been added yet.").FontColor(Colors.Grey.Darken1);
                return;
            }

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(4);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("Activity");
                    header.Cell().Element(HeaderCell).Text("Category");
                    header.Cell().Element(HeaderCell).Text("Duration");
                    header.Cell().Element(HeaderCell).AlignRight().Text("Est. cost");
                });

                foreach (var activity in summary.Activities)
                {
                    table.Cell().Element(BodyCell).Text(activity.Name);
                    table.Cell().Element(BodyCell).Text(activity.Category);
                    table.Cell().Element(BodyCell).Text(FormatDuration(activity.Duration));
                    table.Cell().Element(BodyCell).AlignRight().Text(activity.EstimatedCost.ToCurrencyString());
                }
            });
        });
    }

    private static void ComposeBudget(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Budget by category");

            if (summary.CategoryBreakdown is not { Count: > 0 })
            {
                column.Item().Text("No category limits have been set.").FontColor(Colors.Grey.Darken1);
                return;
            }

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("Category");
                    header.Cell().Element(HeaderCell).AlignRight().Text("Limit");
                    header.Cell().Element(HeaderCell).AlignRight().Text("Spent");
                    header.Cell().Element(HeaderCell).AlignRight().Text("Status");
                });

                foreach (var result in summary.CategoryBreakdown)
                {
                    table.Cell().Element(BodyCell).Text(result.Category.ToString());
                    table.Cell().Element(BodyCell).AlignRight().Text(result.Limit.ToCurrencyString());
                    table.Cell().Element(BodyCell).AlignRight().Text(result.ActualSpent.ToCurrencyString());
                    table.Cell().Element(BodyCell).AlignRight().Text(result.ToStatusLabel());
                }
            });
        });
    }

    private static void ComposeExpenses(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Expenses");

            if (summary.Expenses is not { Count: > 0 })
            {
                column.Item().Text("No expenses have been recorded yet.").FontColor(Colors.Grey.Darken1);
                return;
            }

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("Date");
                    header.Cell().Element(HeaderCell).Text("Category");
                    header.Cell().Element(HeaderCell).Text("Paid by");
                    header.Cell().Element(HeaderCell).AlignRight().Text("Amount");
                });

                foreach (var expense in summary.Expenses.OrderBy(entry => entry.Date))
                {
                    table.Cell().Element(BodyCell).Text(expense.Date.ToString("d MMM yyyy", English));
                    table.Cell().Element(BodyCell).Text(expense.Category);
                    table.Cell().Element(BodyCell).Text(expense.PaidBy);
                    table.Cell().Element(BodyCell).AlignRight().Text(expense.Amount.ToCurrencyString());
                }
            });
        });
    }

    private static void ComposeBalances(IContainer container, TripSummary summary)
    {
        container.Column(column =>
        {
            SectionTitle(column, "Balances");

            if (summary.Settlements is not { Count: > 0 })
            {
                column.Item().Text("Everyone is settled up.").FontColor(Colors.Grey.Darken1);
                return;
            }

            foreach (var payment in summary.Settlements)
            {
                column.Item().Element(BodyCell).Row(row =>
                {
                    row.RelativeItem().Text($"{payment.From} pays {payment.To}");
                    row.ConstantItem(120).AlignRight().Text(payment.Amount.ToCurrencyString()).SemiBold();
                });
            }
        });
    }

    private static void SectionTitle(ColumnDescriptor column, string title)
    {
        column.Item().EnsureSpace(150).PaddingBottom(10).Text(title).FontSize(14).Bold();
    }

    private static string FormatDuration(TimeSpan duration)
    {
        return $"{duration.TotalHours.ToString("0.##", CultureInfo.InvariantCulture)} h";
    }

    private static IContainer HeaderCell(IContainer container)
    {
        return container
            .DefaultTextStyle(style => style.SemiBold())
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Medium)
            .PaddingVertical(7);
    }

    private static IContainer BodyCell(IContainer container)
    {
        return container
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten2)
            .PaddingVertical(7);
    }
}