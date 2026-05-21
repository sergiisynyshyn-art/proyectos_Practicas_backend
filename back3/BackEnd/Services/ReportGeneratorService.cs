using BackEnd.DTOs;
using BackEnd.Models;
using CsvHelper;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.Globalization;

namespace BackEnd.Services;

/// <summary>
/// Servicio para generar reportes en PDF y CSV de escaneos de seguridad
/// Diseño Premium con tema oscuro e identidad visual corporativa
/// </summary>
public class ReportGeneratorService
{
    private readonly ILogger<ReportGeneratorService> _logger;

    // Colores de marca
    private readonly BaseColor DARK_BG = new BaseColor(13, 14, 18);        // #0D0E12
    private readonly BaseColor CARD_BG = new BaseColor(19, 20, 26);        // #13141A
    private readonly BaseColor ACCENT_COLOR = new BaseColor(16, 185, 129); // #10B981
    private readonly BaseColor TEXT_PRIMARY = new BaseColor(255, 255, 255);
    private readonly BaseColor TEXT_SECONDARY = new BaseColor(200, 200, 200);
    private readonly BaseColor CRITICAL_COLOR = new BaseColor(239, 68, 68);    // #EF4444
    private readonly BaseColor HIGH_COLOR = new BaseColor(249, 115, 22);       // #F97316
    private readonly BaseColor MEDIUM_COLOR = new BaseColor(245, 158, 11);     // #F59E0B
    private readonly BaseColor LOW_COLOR = new BaseColor(34, 197, 94);         // #22C55E

    private int _pageNumber = 0;

    public ReportGeneratorService(ILogger<ReportGeneratorService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Genera un PDF premium con diseño oscuro y empresarial
    /// </summary>
    public byte[] GeneratePDF(Scan scan, List<Ejecucion> ejecuciones)
    {
        try
        {
            _pageNumber = 0;
            using (var ms = new MemoryStream())
            {
                var document = new Document(PageSize.A4, 40, 40, 60, 50);
                var writer = PdfWriter.GetInstance(document, ms);
                
                // Event handler para pie de página
                writer.PageEvent = new PdfPageEventHelperCustom(_pageNumber);
                document.Open();

                // Fondo oscuro
                SetDarkBackground(document, writer);

                // Header premium
                AddPremiumHeader(document, scan);

                // Summary Cards
                AddSummaryCards(document, ejecuciones);

                // Gráfico de severidad
                AddSeverityChart(document, ejecuciones);

                // Tabla de Targets
                AddTargetsTable(document, ejecuciones);

                // Nueva página para detalles
                document.NewPage();
                SetDarkBackground(document, writer);

                // Tabla detallada de CVEs
                AddDetailedCVEsTable(document, ejecuciones);

                // Footer
                AddPremiumFooter(document);

                document.Close();
                return ms.ToArray();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generando PDF del escaneo {ScanId}", scan.Id);
            throw;
        }
    }

    private void SetDarkBackground(Document document, PdfWriter writer)
    {
        var bgRect = new Rectangle(0, 0, document.PageSize.Width, document.PageSize.Height);
        bgRect.BackgroundColor = DARK_BG;
        document.SetPageSize(bgRect);
    }

    private void AddPremiumHeader(Document document, Scan scan)
    {
        // Header con fondo oscuro y línea verde
        var headerTable = new PdfPTable(2) { WidthPercentage = 100 };
        headerTable.SetWidths(new float[] { 50, 50 });

        // Logo/Nombre
        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 28, TEXT_PRIMARY);
        var titleCell = new PdfPCell(new Phrase("SECURITY SCAN", titleFont))
        {
            BackgroundColor = CARD_BG,
            Padding = 20,
            BorderColor = ACCENT_COLOR,
            BorderWidth = 2,
            BorderWidthBottom = 3,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        headerTable.AddCell(titleCell);

        // Metadatos
        var metaFont = FontFactory.GetFont(FontFactory.HELVETICA, 11, TEXT_SECONDARY);
        var metaText = $"Fecha: {scan.FechaCreacion:dd/MM/yyyy HH:mm}\nID: {scan.Id.ToString().Substring(0, 8)}...\nEstado: {scan.Estado}";
        var metaCell = new PdfPCell(new Phrase(metaText, metaFont))
        {
            BackgroundColor = CARD_BG,
            Padding = 20,
            BorderColor = ACCENT_COLOR,
            BorderWidth = 2,
            BorderWidthBottom = 3,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        headerTable.AddCell(metaCell);

        document.Add(headerTable);
        document.Add(new Paragraph(" "));

        // Título del escaneo
        var scanTitleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 18, ACCENT_COLOR);
        var scanTitle = new Paragraph(scan.Nombre ?? "Escaneo Sin Nombre", scanTitleFont)
        {
            SpacingBefore = 10,
            SpacingAfter = 10
        };
        document.Add(scanTitle);
    }

    private void AddSummaryCards(Document document, List<Ejecucion> ejecuciones)
    {
        var totalCves = GetAllCVEs(ejecuciones);
        var critical = totalCves.Count(c => c.Severidad == "Critica" || c.Severidad == "Critical");
        var high = totalCves.Count(c => c.Severidad == "Alta" || c.Severidad == "High");
        var medium = totalCves.Count(c => c.Severidad == "Media" || c.Severidad == "Medium");
        var low = totalCves.Count(c => c.Severidad == "Baja" || c.Severidad == "Low");
        var totalTargets = ejecuciones.SelectMany(e => e.Targets).Distinct().Count();

        var cardsTable = new PdfPTable(5) { WidthPercentage = 100 };
        cardsTable.SetWidths(new float[] { 20, 20, 20, 20, 20 });

        // Card: Total Targets
        AddSummaryCard(cardsTable, "Targets", totalTargets.ToString(), ACCENT_COLOR);

        // Card: Total Vulnerabilidades
        AddSummaryCard(cardsTable, "Vulnerabilidades", totalCves.Count.ToString(), TEXT_SECONDARY);

        // Card: Críticas
        AddSummaryCard(cardsTable, "Críticas", critical.ToString(), CRITICAL_COLOR);

        // Card: Altas
        AddSummaryCard(cardsTable, "Altas", high.ToString(), HIGH_COLOR);

        // Card: Medias
        AddSummaryCard(cardsTable, "Medias", medium.ToString(), MEDIUM_COLOR);

        document.Add(cardsTable);
        document.Add(new Paragraph(" "));
    }

    private void AddSummaryCard(PdfPTable table, string label, string value, BaseColor color)
    {
        var labelFont = FontFactory.GetFont(FontFactory.HELVETICA, 10, TEXT_SECONDARY);
        var valueFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 24, color);

        var cardContent = new PdfPTable(1);
        cardContent.SetWidths(new float[] { 100 });

        var labelCell = new PdfPCell(new Phrase(label, labelFont))
        {
            BackgroundColor = CARD_BG,
            Padding = 8,
            Border = PdfPCell.NO_BORDER,
            HorizontalAlignment = Element.ALIGN_CENTER
        };
        cardContent.AddCell(labelCell);

        var valueCell = new PdfPCell(new Phrase(value, valueFont))
        {
            BackgroundColor = CARD_BG,
            Padding = 12,
            Border = PdfPCell.NO_BORDER,
            HorizontalAlignment = Element.ALIGN_CENTER,
            BorderColorBottom = color,
            BorderWidthBottom = 3
        };
        cardContent.AddCell(valueCell);

        var mainCell = new PdfPCell(cardContent)
        {
            BackgroundColor = CARD_BG,
            Padding = 0,
            Border = PdfPCell.BOX,
            BorderColor = color,
            BorderWidth = 1,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        table.AddCell(mainCell);
    }

    private void AddSeverityChart(Document document, List<Ejecucion> ejecuciones)
    {
        var sectionTitle = new Paragraph("DISTRIBUCIÓN DE SEVERIDAD", 
            FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 14, ACCENT_COLOR))
        {
            SpacingBefore = 15,
            SpacingAfter = 15
        };
        document.Add(sectionTitle);

        var totalCves = GetAllCVEs(ejecuciones);
        var critical = totalCves.Count(c => c.Severidad == "Critica" || c.Severidad == "Critical");
        var high = totalCves.Count(c => c.Severidad == "Alta" || c.Severidad == "High");
        var medium = totalCves.Count(c => c.Severidad == "Media" || c.Severidad == "Medium");
        var low = totalCves.Count(c => c.Severidad == "Baja" || c.Severidad == "Low");
        var total = critical + high + medium + low;

        var chartTable = new PdfPTable(2) { WidthPercentage = 100 };
        chartTable.SetWidths(new float[] { 25, 75 });

        // Crear barras de severidad
        AddSeverityBar(chartTable, "Crítica", critical, total, CRITICAL_COLOR);
        AddSeverityBar(chartTable, "Alta", high, total, HIGH_COLOR);
        AddSeverityBar(chartTable, "Media", medium, total, MEDIUM_COLOR);
        AddSeverityBar(chartTable, "Baja", low, total, LOW_COLOR);

        document.Add(chartTable);
        document.Add(new Paragraph(" "));
    }

    private void AddSeverityBar(PdfPTable table, string label, int count, int total, BaseColor color)
    {
        var labelFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10, TEXT_PRIMARY);
        var labelCell = new PdfPCell(new Phrase($"{label} ({count})", labelFont))
        {
            BackgroundColor = CARD_BG,
            Padding = 8,
            Border = PdfPCell.NO_BORDER,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        table.AddCell(labelCell);

        // Barra de progreso
        var barTable = new PdfPTable(2);
        double percentage = total > 0 ? (double)count / total * 100 : 0;
        barTable.SetWidths(new float[] { (float)percentage, 100 - (float)percentage });

        var filledBar = new PdfPCell(new Phrase(""))
        {
            BackgroundColor = color,
            Padding = 6,
            Border = PdfPCell.NO_BORDER,
            FixedHeight = 25
        };
        barTable.AddCell(filledBar);

        var emptyBar = new PdfPCell(new Phrase(""))
        {
            BackgroundColor = CARD_BG,
            Padding = 6,
            Border = PdfPCell.NO_BORDER,
            FixedHeight = 25
        };
        barTable.AddCell(emptyBar);

        var barCell = new PdfPCell(barTable)
        {
            BackgroundColor = DARK_BG,
            Padding = 0,
            Border = PdfPCell.BOX,
            BorderColor = color,
            BorderWidth = 1
        };
        table.AddCell(barCell);
    }

    private void AddTargetsTable(Document document, List<Ejecucion> ejecuciones)
    {
        var sectionTitle = new Paragraph("TARGETS ESCANEADOS", 
            FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 14, ACCENT_COLOR))
        {
            SpacingBefore = 15,
            SpacingAfter = 15
        };
        document.Add(sectionTitle);

        var targetsTable = new PdfPTable(5) { WidthPercentage = 100 };
        targetsTable.SetWidths(new float[] { 20, 15, 15, 20, 30 });

        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10, TEXT_PRIMARY);
        AddTableHeader(targetsTable, "Target", headerFont);
        AddTableHeader(targetsTable, "Hallazgos", headerFont);
        AddTableHeader(targetsTable, "Críticos", headerFont);
        AddTableHeader(targetsTable, "Altos", headerFont);
        AddTableHeader(targetsTable, "Productos Afectados", headerFont);

        var cellFont = FontFactory.GetFont(FontFactory.HELVETICA, 9, TEXT_PRIMARY);
        int rowIndex = 0;

        foreach (var ejecucion in ejecuciones)
        {
            foreach (var target in ejecucion.Targets)
            {
                var cves = target.Hallazgos?.SelectMany(h => h.CPE?.CveCpes ?? new List<CVE_CPE>())
                    .Select(cc => cc.CVE)
                    .Distinct()
                    .ToList() ?? new List<CVE>();

                var critical = cves.Count(c => c.Severidad == "Critica" || c.Severidad == "Critical");
                var high = cves.Count(c => c.Severidad == "Alta" || c.Severidad == "High");
                var products = target.Hallazgos?.Select(h => h.CPE?.NombreProducto ?? "N/A").Distinct().Take(3) ?? new List<string>();

                var bgColor = rowIndex % 2 == 0 ? CARD_BG : new BaseColor(15, 16, 20); // Zebra striping sutil

                AddTableCellWithBg(targetsTable, target.DiscoveryTargetsIp ?? target.DiscoveryTargetsDomains ?? "N/A", cellFont, bgColor);
                AddTableCellWithBg(targetsTable, cves.Count.ToString(), cellFont, bgColor);
                AddTableCellWithBg(targetsTable, critical.ToString(), cellFont, bgColor);
                AddTableCellWithBg(targetsTable, high.ToString(), cellFont, bgColor);
                AddTableCellWithBg(targetsTable, string.Join(", ", products), cellFont, bgColor);

                rowIndex++;
            }
        }

        document.Add(targetsTable);
        document.Add(new Paragraph(" "));
    }

    private void AddDetailedCVEsTable(Document document, List<Ejecucion> ejecuciones)
    {
        var sectionTitle = new Paragraph("VULNERABILIDADES DETALLADAS", 
            FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 14, ACCENT_COLOR))
        {
            SpacingBefore = 15,
            SpacingAfter = 15
        };
        document.Add(sectionTitle);

        var cveTable = new PdfPTable(6) { WidthPercentage = 100 };
        cveTable.SetWidths(new float[] { 15, 15, 15, 10, 20, 25 });

        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10, TEXT_PRIMARY);
        AddTableHeader(cveTable, "CVE", headerFont);
        AddTableHeader(cveTable, "Producto", headerFont);
        AddTableHeader(cveTable, "Severidad", headerFont);
        AddTableHeader(cveTable, "CVSS", headerFont);
        AddTableHeader(cveTable, "Fecha Pub.", headerFont);
        AddTableHeader(cveTable, "Descripción", headerFont);

        var cellFont = FontFactory.GetFont(FontFactory.HELVETICA, 8, TEXT_PRIMARY);
        var allCves = GetAllCVEsWithProducts(ejecuciones);

        int rowIndex = 0;
        foreach (var cveItem in allCves.Take(50)) // Limitar a 50 CVEs
        {
            var bgColor = rowIndex % 2 == 0 ? CARD_BG : new BaseColor(15, 16, 20); // Zebra striping

                AddTableCellWithBg(cveTable, cveItem.CVE?.Codigo ?? "N/A", cellFont, bgColor);
                AddTableCellWithBg(cveTable, cveItem.ProductName ?? "N/A", cellFont, bgColor);
                
                // Severidad con badge de color
                AddSeverityBadge(cveTable, cveItem.CVE?.Severidad ?? "N/A", cellFont);
                
                AddTableCellWithBg(cveTable, (cveItem.CVE?.ScoreCvss ?? 0m).ToString("F1"), cellFont, bgColor);
                AddTableCellWithBg(cveTable, cveItem.CVE?.FechaPublicacion.ToString("dd/MM/yyyy") ?? "N/A", cellFont, bgColor);
            
            var description = cveItem.CVE?.Descripcion ?? "Sin descripción";
            if (description.Length > 40)
                description = description.Substring(0, 40) + "...";
            AddTableCellWithBg(cveTable, description, cellFont, bgColor);

            rowIndex++;
        }

        document.Add(cveTable);
    }

    private void AddSeverityBadge(PdfPTable table, string severity, Font font)
    {
        BaseColor badgeColor = severity.ToLower() switch
        {
            var s when s.Contains("critica") || s.Contains("critical") => CRITICAL_COLOR,
            var s when s.Contains("alta") || s.Contains("high") => HIGH_COLOR,
            var s when s.Contains("media") || s.Contains("medium") => MEDIUM_COLOR,
            _ => LOW_COLOR
        };

        var cell = new PdfPCell(new Phrase(severity, font))
        {
            BackgroundColor = badgeColor,
            Padding = 5,
            Border = PdfPCell.NO_BORDER,
            HorizontalAlignment = Element.ALIGN_CENTER
        };
        table.AddCell(cell);
    }

    private void AddPremiumFooter(Document document)
    {
        document.Add(new Paragraph(" "));
        var footerFont = FontFactory.GetFont(FontFactory.HELVETICA, 8, TEXT_SECONDARY);
        var footer = new Paragraph("CONFIDENCIAL - Este reporte contiene información sensible de seguridad\nGenerado: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"), footerFont)
        {
            Alignment = Element.ALIGN_CENTER
        };
        document.Add(footer);
    }

    private void AddTableHeader(PdfPTable table, string text, Font font)
    {
        var cell = new PdfPCell(new Phrase(text, font))
        {
            BackgroundColor = ACCENT_COLOR,
            Padding = 8,
            Border = PdfPCell.NO_BORDER,
            HorizontalAlignment = Element.ALIGN_CENTER
        };
        table.AddCell(cell);
    }

    private void AddTableCellWithBg(PdfPTable table, string text, Font font, BaseColor bgColor)
    {
        var cell = new PdfPCell(new Phrase(text, font))
        {
            BackgroundColor = bgColor,
            Padding = 8,
            Border = PdfPCell.NO_BORDER,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        table.AddCell(cell);
    }

    private List<CVE> GetAllCVEs(List<Ejecucion> ejecuciones)
    {
        return ejecuciones.SelectMany(e => e.Targets)
            .SelectMany(t => t.Hallazgos ?? new List<Hallazgo>())
            .SelectMany(h => h.CPE?.CveCpes ?? new List<CVE_CPE>())
            .Select(cc => cc.CVE)
            .Distinct()
            .ToList();
    }

    private List<(CVE CVE, string ProductName)> GetAllCVEsWithProducts(List<Ejecucion> ejecuciones)
    {
        return ejecuciones.SelectMany(e => e.Targets)
            .SelectMany(t => t.Hallazgos ?? new List<Hallazgo>())
            .SelectMany(h => h.CPE?.CveCpes ?? new List<CVE_CPE>(), (h, cc) => new { Hallazgo = h, CVE = cc.CVE })
            .Select(x => (x.CVE, x.Hallazgo.CPE?.NombreProducto ?? "N/A"))
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Genera un CSV con los datos del escaneo
    /// </summary>
    public byte[] GenerateCSV(Scan scan, List<Ejecucion> ejecuciones)
    {
        try
        {
            using (var ms = new MemoryStream())
            using (var writer = new StreamWriter(ms))
            using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
            {
                // Información general
                csv.WriteField("REPORTE DE ESCANEO DE SEGURIDAD");
                csv.NextRecord();
                csv.WriteField($"Nombre del Escaneo");
                csv.WriteField(scan.Nombre);
                csv.NextRecord();
                csv.WriteField($"ID Escaneo");
                csv.WriteField(scan.Id);
                csv.NextRecord();
                csv.WriteField($"Fecha de Creación");
                csv.WriteField(scan.FechaCreacion);
                csv.NextRecord();
                csv.WriteField($"Estado");
                csv.WriteField(scan.Estado);
                csv.NextRecord();
                csv.WriteField($"Período");
                csv.WriteField(scan.Periodo);
                csv.NextRecord();
                csv.NextRecord();

                // Tabla de Targets
                csv.WriteField("TARGETS ESCANEADOS");
                csv.NextRecord();
                csv.WriteField("ID Target");
                csv.WriteField("IP");
                csv.WriteField("Dominio");
                csv.NextRecord();

                foreach (var ejecucion in ejecuciones)
                {
                    foreach (var target in ejecucion.Targets)
                    {
                        csv.WriteField(target.Id.ToString());
                        csv.WriteField(target.DiscoveryTargetsIp ?? "N/A");
                        csv.WriteField(target.DiscoveryTargetsDomains ?? "N/A");
                        csv.NextRecord();
                    }
                }

                csv.NextRecord();
                csv.WriteField("VULNERABILIDADES");
                csv.NextRecord();
                csv.WriteField("CVE");
                csv.WriteField("Código");
                csv.WriteField("Descripción");
                csv.WriteField("Severidad");
                csv.WriteField("CVSS");
                csv.WriteField("Fecha Publicación");
                csv.WriteField("Producto");
                csv.NextRecord();

                foreach (var ejecucion in ejecuciones)
                {
                    foreach (var target in ejecucion.Targets)
                    {
                        foreach (var hallazgo in target.Hallazgos ?? new List<Hallazgo>())
                        {
                            foreach (var cve in hallazgo.CPE?.CveCpes ?? new List<CVE_CPE>())
                            {
                                csv.WriteField(cve.CVE?.Id.ToString() ?? "N/A");
                                csv.WriteField(cve.CVE?.Codigo ?? "N/A");
                                csv.WriteField(cve.CVE?.Descripcion ?? "N/A");
                                csv.WriteField(cve.CVE?.Severidad ?? "N/A");
                                csv.WriteField(cve.CVE?.ScoreCvss ?? 0);
                                csv.WriteField(cve.CVE?.FechaPublicacion.ToString("yyyy-MM-dd") ?? "N/A");
                                csv.WriteField(hallazgo.CPE?.NombreProducto ?? "N/A");
                                csv.NextRecord();
                            }
                        }
                    }
                }

                writer.Flush();
                return ms.ToArray();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generando CSV del escaneo {ScanId}", scan.Id);
            throw;
        }
    }
}

/// <summary>
/// Helper para numeración de páginas en el PDF
/// </summary>
public class PdfPageEventHelperCustom : iTextSharp.text.pdf.PdfPageEventHelper
{
    private int _pageNumber = 0;

    public PdfPageEventHelperCustom(int startPage = 0)
    {
        _pageNumber = startPage;
    }

    public override void OnEndPage(PdfWriter writer, Document document)
    {
        _pageNumber++;
        var footer = new Phrase($"Página {_pageNumber}", FontFactory.GetFont(FontFactory.HELVETICA, 8, new BaseColor(100, 100, 100)));
        ColumnText.ShowTextAligned(writer.DirectContent, Element.ALIGN_RIGHT, footer,
            document.Right - 40, document.Bottom + 20, 0);
    }
}

