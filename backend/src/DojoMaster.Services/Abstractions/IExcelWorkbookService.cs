namespace DojoMaster.Services.Abstractions;

public sealed record ExcelSheetData(
    string Name,
    IReadOnlyList<IReadOnlyList<string>> Rows);

public interface IExcelWorkbookService
{
    byte[] BuildWorkbook(IReadOnlyList<ExcelSheetData> sheets);
    IReadOnlyList<IReadOnlyList<string>> ReadFirstSheetRows(Stream xlsxStream);
}
