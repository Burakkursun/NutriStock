using System.Xml.Linq;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Documents;

// ─────────────────────────────────────────────────────────────────
// Faz 4B — Belgeyi UBL-TR 1.2 "DespatchAdvice" (e-İrsaliye) XML'ine çevirir.
//
// DÜRÜST KAPSAM: Bu, entegratöre iletilecek/arşivlenecek YAPISAL UBL-TR
// belgesidir. Gerçek GİB gönderimi için ayrıca mali mühür/e-imza ve bir
// entegratör (Uyumsoft/Foriba/Logo İşbaşı vb.) gerekir — o katman Faz 5'te.
// Bu çıktı, o entegrasyona hazır standart XML'i üretir.
// ─────────────────────────────────────────────────────────────────
public record GetDocumentUblQuery(Guid Id) : IRequest<string?>;

public class GetDocumentUblQueryHandler : IRequestHandler<GetDocumentUblQuery, string?>
{
    private readonly IApplicationDbContext _db;
    public GetDocumentUblQueryHandler(IApplicationDbContext db) { _db = db; }

    // UBL-TR ad alanları.
    static readonly XNamespace ns  = "urn:oasis:names:specification:ubl:schema:xsd:DespatchAdvice-2";
    static readonly XNamespace cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    static readonly XNamespace cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    public async Task<string?> Handle(GetDocumentUblQuery req, CancellationToken ct)
    {
        var doc = await _db.Documents.AsNoTracking()
            .Include(d => d.Party)
            .Include(d => d.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(d => d.Id == req.Id, ct);
        if (doc == null) return null;

        var company = await _db.CompanyProfiles.AsNoTracking().FirstOrDefaultAsync(ct);
        var currency = company?.Currency ?? "TRY";

        // Tedarikçi (biz) tarafı — İrsaliye Giriş dışındaki türlerde göndericiyiz.
        XElement SupplierParty() => Party(
            company?.Name ?? "Firma",
            company?.TaxNo,
            company?.Address,
            null,
            company?.Phone,
            company?.Email);

        // Müşteri/karşı taraf.
        XElement CustomerParty() => Party(
            doc.Party?.Name ?? "Musteri",
            doc.Party?.TaxNo,
            doc.Party?.Address,
            doc.Party?.City,
            doc.Party?.Phone,
            doc.Party?.Email);

        var lines = doc.Lines.Select((l, i) => new XElement(cac + "DespatchLine",
            new XElement(cbc + "ID", (i + 1).ToString()),
            new XElement(cbc + "DeliveredQuantity",
                new XAttribute("unitCode", UnitCode(l.Product?.Unit.ToString())),
                Dec(l.Quantity)),
            new XElement(cac + "OrderLineReference",
                new XElement(cbc + "LineID", (i + 1).ToString())),
            new XElement(cac + "Item",
                new XElement(cbc + "Name", l.Product?.Name ?? "Urun"),
                l.Product?.Barcode is { Length: > 0 } bc
                    ? new XElement(cac + "SellersItemIdentification", new XElement(cbc + "ID", bc))
                    : null)
        ));

        var root = new XElement(ns + "DespatchAdvice",
            new XAttribute(XNamespace.Xmlns + "cac", cac.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "cbc", cbc.NamespaceName),
            new XElement(cbc + "UBLVersionID", "2.1"),
            new XElement(cbc + "CustomizationID", "TR1.2"),
            new XElement(cbc + "ProfileID", "TEMELIRSALIYE"),
            new XElement(cbc + "ID", string.IsNullOrWhiteSpace(doc.DocumentNo) ? doc.Id.ToString("N")[..10] : doc.DocumentNo),
            new XElement(cbc + "CopyIndicator", "false"),
            new XElement(cbc + "UUID", doc.Id.ToString()),
            new XElement(cbc + "IssueDate", doc.DocumentDate.ToString("yyyy-MM-dd")),
            new XElement(cbc + "IssueTime", doc.DocumentDate.ToString("HH:mm:ss")),
            new XElement(cbc + "DespatchAdviceTypeCode", "SEVK"),
            string.IsNullOrWhiteSpace(doc.Notes) ? null : new XElement(cbc + "Note", doc.Notes),
            new XElement(cac + "DespatchSupplierParty", SupplierParty()),
            new XElement(cac + "DeliveryCustomerParty", CustomerParty()),
            new XElement(cac + "Shipment",
                new XElement(cbc + "ID", "1"),
                new XElement(cac + "Consignment",
                    new XElement(cbc + "ID", "1"),
                    new XElement(cbc + "TotalInvoiceAmount", new XAttribute("currencyID", currency), Dec(doc.TotalAmount)))),
            lines
        );

        var xdoc = new XDocument(new XDeclaration("1.0", "UTF-8", null), root);
        return xdoc.Declaration + "\n" + xdoc.ToString();
    }

    // UBL-TR Party bloğu.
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

    // Birim → UBL/UN-ECE kodu (yaygın olanlar).
    static string UnitCode(string? unit) => unit switch
    {
        "KG" => "KGM",
        "Litre" => "LTR",
        "Gram" => "GRM",
        "Meter" => "MTR",
        "SquareMeter" => "MTK",
        "Ton" => "TNE",
        "Box" => "BX",
        "Package" => "PK",
        "Roll" => "RO",
        _ => "C62",   // adet/genel
    };

    static string Dec(decimal v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
