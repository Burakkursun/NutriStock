using System.Globalization;
using System.Xml.Linq;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Documents;

// ─────────────────────────────────────────────────────────────────
// Faz 4H — Belgeyi UBL-TR 1.2 "Invoice" (e-Fatura) XML'ine çevirir.
//
// DÜRÜST KAPSAM: Bu, yapısal olarak geçerli bir UBL-TR fatura XML'idir
// (KDV toplamı + yasal parasal toplam + fatura satırları). GERÇEK e-Fatura
// gönderimi için ayrıca GİB kaydı, mali mühür/e-imza ve bir ÖZEL ENTEGRATÖR
// (Logo/Mikro/Foriba/Uyumsoft…) hesabı gerekir — bunlar dış/hukuki adımlardır.
// Bu çıktı, o entegrasyona hazır standart XML'i üretir ("e-Fatura hazır").
// ─────────────────────────────────────────────────────────────────
public record GetInvoiceUblQuery(Guid Id) : IRequest<string?>;

public class GetInvoiceUblQueryHandler : IRequestHandler<GetInvoiceUblQuery, string?>
{
    private readonly IApplicationDbContext _db;
    public GetInvoiceUblQueryHandler(IApplicationDbContext db) { _db = db; }

    // Varsayılan KDV oranı (%). Ürün/kategori bazlı oran ileride eklenebilir.
    const decimal VatRate = 20m;

    static readonly XNamespace ns  = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    static readonly XNamespace cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    static readonly XNamespace cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    public async Task<string?> Handle(GetInvoiceUblQuery req, CancellationToken ct)
    {
        var doc = await _db.Documents.AsNoTracking()
            .Include(d => d.Party)
            .Include(d => d.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(d => d.Id == req.Id, ct);
        if (doc == null) return null;

        var company = await _db.CompanyProfiles.AsNoTracking().FirstOrDefaultAsync(ct);
        var currency = company?.Currency ?? "TRY";

        // Tutarlar: LineTotal = KDV hariç satır tutarı kabul edilir.
        decimal lineExtension = doc.Lines.Sum(l => l.LineTotal);
        if (lineExtension <= 0) lineExtension = doc.TotalAmount; // yedek
        decimal vat = decimal.Round(lineExtension * VatRate / 100m, 2);
        decimal taxInclusive = lineExtension + vat;

        var invoiceLines = doc.Lines.Select((l, i) =>
        {
            var lineNet = l.LineTotal > 0 ? l.LineTotal : l.Quantity * l.UnitPrice;
            var lineVat = decimal.Round(lineNet * VatRate / 100m, 2);
            return new XElement(cac + "InvoiceLine",
                new XElement(cbc + "ID", (i + 1).ToString()),
                new XElement(cbc + "InvoicedQuantity",
                    new XAttribute("unitCode", UnitCode(l.Product?.Unit.ToString())), Dec(l.Quantity)),
                new XElement(cbc + "LineExtensionAmount", new XAttribute("currencyID", currency), Dec(lineNet)),
                TaxTotal(lineVat, lineNet, currency),
                new XElement(cac + "Item",
                    new XElement(cbc + "Name", l.Product?.Name ?? "Urun"),
                    l.Product?.Barcode is { Length: > 0 } bc
                        ? new XElement(cac + "SellersItemIdentification", new XElement(cbc + "ID", bc))
                        : null),
                new XElement(cac + "Price",
                    new XElement(cbc + "PriceAmount", new XAttribute("currencyID", currency), Dec(l.UnitPrice)))
            );
        });

        var root = new XElement(ns + "Invoice",
            new XAttribute(XNamespace.Xmlns + "cac", cac.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "cbc", cbc.NamespaceName),
            new XElement(cbc + "UBLVersionID", "2.1"),
            new XElement(cbc + "CustomizationID", "TR1.2"),
            new XElement(cbc + "ProfileID", "TICARIFATURA"),
            new XElement(cbc + "ID", string.IsNullOrWhiteSpace(doc.DocumentNo) ? doc.Id.ToString("N")[..10] : doc.DocumentNo),
            new XElement(cbc + "CopyIndicator", "false"),
            new XElement(cbc + "UUID", doc.Id.ToString()),
            new XElement(cbc + "IssueDate", doc.DocumentDate.ToString("yyyy-MM-dd")),
            new XElement(cbc + "IssueTime", doc.DocumentDate.ToString("HH:mm:ss")),
            new XElement(cbc + "InvoiceTypeCode", "SATIS"),
            string.IsNullOrWhiteSpace(doc.Notes) ? null : new XElement(cbc + "Note", doc.Notes),
            new XElement(cbc + "DocumentCurrencyCode", currency),
            new XElement(cbc + "LineCountNumeric", doc.Lines.Count.ToString()),
            new XElement(cac + "AccountingSupplierParty", Party(
                company?.Name ?? "Firma", company?.TaxNo, company?.Address, null, company?.Phone, company?.Email)),
            new XElement(cac + "AccountingCustomerParty", Party(
                doc.Party?.Name ?? "Musteri", doc.Party?.TaxNo, doc.Party?.Address, doc.Party?.City, doc.Party?.Phone, doc.Party?.Email)),
            TaxTotal(vat, lineExtension, currency),
            new XElement(cac + "LegalMonetaryTotal",
                new XElement(cbc + "LineExtensionAmount", new XAttribute("currencyID", currency), Dec(lineExtension)),
                new XElement(cbc + "TaxExclusiveAmount", new XAttribute("currencyID", currency), Dec(lineExtension)),
                new XElement(cbc + "TaxInclusiveAmount", new XAttribute("currencyID", currency), Dec(taxInclusive)),
                new XElement(cbc + "PayableAmount", new XAttribute("currencyID", currency), Dec(taxInclusive))),
            invoiceLines
        );

        var xdoc = new XDocument(new XDeclaration("1.0", "UTF-8", null), root);
        return xdoc.Declaration + "\n" + xdoc.ToString();
    }

    static XElement TaxTotal(decimal taxAmount, decimal taxableAmount, string currency) =>
        new XElement(cac + "TaxTotal",
            new XElement(cbc + "TaxAmount", new XAttribute("currencyID", currency), Dec(taxAmount)),
            new XElement(cac + "TaxSubtotal",
                new XElement(cbc + "TaxableAmount", new XAttribute("currencyID", currency), Dec(taxableAmount)),
                new XElement(cbc + "TaxAmount", new XAttribute("currencyID", currency), Dec(taxAmount)),
                new XElement(cbc + "Percent", Dec(VatRate)),
                new XElement(cac + "TaxCategory",
                    new XElement(cac + "TaxScheme",
                        new XElement(cbc + "Name", "KDV"),
                        new XElement(cbc + "TaxTypeCode", "0015")))));

    static XElement Party(string name, string? taxNo, string? address, string? city, string? phone, string? email)
    {
        var party = new XElement(cac + "Party");
        if (!string.IsNullOrWhiteSpace(taxNo))
            party.Add(new XElement(cac + "PartyIdentification",
                new XElement(cbc + "ID", new XAttribute("schemeID", taxNo.Length == 11 ? "TCKN" : "VKN"), taxNo)));
        party.Add(new XElement(cac + "PartyName", new XElement(cbc + "Name", name)));
        var postal = new XElement(cac + "PostalAddress");
        if (!string.IsNullOrWhiteSpace(address)) postal.Add(new XElement(cbc + "StreetName", address));
        postal.Add(new XElement(cbc + "CitySubdivisionName", city ?? "-"));
        postal.Add(new XElement(cbc + "CityName", city ?? "-"));
        postal.Add(new XElement(cac + "Country", new XElement(cbc + "Name", "Türkiye")));
        party.Add(postal);
        if (!string.IsNullOrWhiteSpace(phone) || !string.IsNullOrWhiteSpace(email))
        {
            var contact = new XElement(cac + "Contact");
            if (!string.IsNullOrWhiteSpace(phone)) contact.Add(new XElement(cbc + "Telephone", phone));
            if (!string.IsNullOrWhiteSpace(email)) contact.Add(new XElement(cbc + "ElectronicMail", email));
            party.Add(contact);
        }
        return party;
    }

    static string UnitCode(string? unit) => unit switch
    {
        "KG" => "KGM", "Litre" => "LTR", "Gram" => "GRM", "Meter" => "MTR",
        "SquareMeter" => "MTK", "Ton" => "TNE", "Box" => "BX", "Package" => "PK", "Roll" => "RO",
        _ => "C62",
    };

    static string Dec(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
}
