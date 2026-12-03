using TravelPlanner.Reports;

namespace TravelPlanner.Service;

public interface IPDFExportService
{
    byte[] ExportToPdf(TripSummary summary);
}
