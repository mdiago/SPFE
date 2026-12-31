/*
    This file is part of the SPFE (R) project.
    Copyright (c) 2025-2026 Irene Solutions SL
    Authors: Irene Solutions SL.

    This program is free software; you can redistribute it and/or modify
    it under the terms of the GNU Affero General Public License version 3
    as published by the Free Software Foundation with the addition of the
    following permission added to Section 15 as permitted in Section 7(a):
    FOR ANY PART OF THE COVERED WORK IN WHICH THE COPYRIGHT IS OWNED BY
    IRENE SOLUTIONS SL. IRENE SOLUTIONS SL DISCLAIMS THE WARRANTY OF NON INFRINGEMENT
    OF THIRD PARTY RIGHTS
    
    This program is distributed in the hope that it will be useful, but
    WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY
    or FITNESS FOR _Cac PARTICULAR PURPOSE.
    See the GNU Affero General Public License for more details.
    You should have received a copy of the GNU Affero General Public License
    along with this program; if not, see http://www.gnu.org/licenses or write to
    the Free Software Foundation, Inc., 51 Franklin Street, Fifth Floor,
    Boston, MA, 02110-1301 USA, or download the license from the following URL:
        http://www.irenesolutions.com/terms-of-use.pdf
    
    The interactive user interfaces in modified source and object code versions
    of this program must display Appropriate Legal Notices, as required under
    Section 5 of the GNU Affero General Public License.
    
    You can be released from the requirements of the license by purchasing
    a commercial license. Buying such a license is mandatory as soon as you
    develop commercial activities involving the SPFE software without
    disclosing the source code of your own applications.
    These activities include: offering paid services to customers as an ASP,
    serving SPFE XML data on the fly in a web application, shipping SPFE
    with a closed source product.
    
    For more information, please contact Irene Solutions SL. at this
    address: info@irenesolutions.com
 */

using System;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using SPFE.Business.Invoice;

namespace SPFE.Ubl
{

    /// <summary>
    /// Serializador del perfil inicial SPFE: factura ordinaria nacional EUR, IVA general, sin descuentos, retenciones ni recargos.
    /// </summary>
    public static class UblInvoiceSerializer
    {
        #region Variables Privadas Estáticos

        /// <summary>
        /// Espacios de nombres de los componentes UBL utilizados al construir o leer el documento.
        /// </summary>
        private static readonly XNamespace _Cbc = UblXml.Cbc, _Cac = UblXml.Cac, _Invoice = UblXml.InvoiceNamespace;

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Representa un decimal con separador invariable y sin ceros decimales innecesarios.
        /// </summary>
        /// <param name="value">Valor que se comprueba o representa.</param>
        /// <returns>Representación textual independiente de la configuración regional.</returns>
        private static string Number(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

        /// <summary>
        /// Redondea un importe a dos decimales, alejando de cero los valores intermedios.
        /// </summary>
        /// <param name="value">Valor que se comprueba o representa.</param>
        /// <returns>Importe redondeado para los cálculos monetarios.</returns>
        private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Construye un componente básico UBL con el contenido indicado.
        /// </summary>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <param name="value">Valor que se comprueba o representa.</param>
        /// <returns>Elemento del espacio de nombres CommonBasicComponents.</returns>
        private static XElement Basic(string name, object value) => new XElement(_Cbc + name, value);

        /// <summary>
        /// Construye un importe UBL expresado en EUR.
        /// </summary>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <param name="value">Valor que se comprueba o representa.</param>
        /// <returns>Elemento monetario con atributo currencyID y decimal invariable.</returns>
        private static XElement Money(string name, decimal value) => new XElement(_Cbc + name, new XAttribute("currencyID", "EUR"), Number(value));

        /// <summary>
        /// Comprueba que un dato textual obligatorio tiene contenido.
        /// </summary>
        /// <param name="value">Valor que se comprueba o representa.</param>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        private static void Required(string value, string name)
        { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Falta " + name); }

        #endregion

        #region Métodos Públicos Estáticos

        /// <summary>
        /// Valida el perfil implementado y genera el documento UBL 2.5 a partir de las líneas de la factura.
        /// </summary>
        /// <param name="invoice">Factura de negocio o documento UBL que se procesa.</param>
        /// <param name="options">Domicilios, medio de pago e indicador de copia utilizados en el perfil UBL.</param>
        /// <returns>Documento UBL sin firma. No modifica la factura ni sus totales JSON.</returns>
        /// <exception cref="ArgumentException">Faltan datos obligatorios o existen importes incoherentes.</exception>
        /// <exception cref="NotSupportedException">La factura requiere un perfil fiscal todavía no implementado.</exception>
        public static XmlDocument Serialize(Invoice invoice, UblInvoiceOptions options)
        {
            if (invoice == null)
                throw new ArgumentNullException(nameof(invoice));
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            Required(invoice.InvoiceID, "InvoiceID"); Required(invoice.SellerID, "SellerID");
            Required(invoice.BuyerID, "BuyerID"); Required(invoice.SellerName, "SellerName"); Required(invoice.BuyerName, "BuyerName");
            if (invoice.CurrencyID != "EUR" || (!string.IsNullOrEmpty(invoice.InvoiceType) && invoice.InvoiceType != "380"))
                throw new NotSupportedException("Este perfil admite InvoiceType 380 y moneda EUR.");
            if (invoice.InvoiceDate == default(DateTime) || !invoice.DueDate.HasValue || invoice.DueDate.Value.Date < invoice.InvoiceDate.Date)
                throw new ArgumentException("Se requieren fechas de emisión y vencimiento coherentes.");
            if (!string.IsNullOrEmpty(invoice.RectificationType) || (invoice.RectificationItems != null && invoice.RectificationItems.Count != 0) ||
                invoice.RectificationTaxBase != 0 || invoice.RectificationTaxAmount != 0 || invoice.RectificationTaxAmountSurcharge != 0 ||
                invoice.TotalTaxWithheld != 0 || (invoice.Installments != null && invoice.Installments.Count != 0) ||
                (invoice.Parties != null && invoice.Parties.Count != 0) || !string.IsNullOrEmpty(invoice.BuyerIDType))
                throw new NotSupportedException("Rectificaciones, vencimientos múltiples e interlocutores/identificadores alternativos requieren otro perfil. Use Seller y Buyer en las opciones UBL.");
            if (!string.IsNullOrEmpty(invoice.BuyerCountryID) && invoice.BuyerCountryID != "ES")
                throw new NotSupportedException("Este perfil sólo admite destinatarios nacionales.");
            Required(options.PaymentMeansCode, "PaymentMeansCode");
            if (options.PaymentMeansCode != "1" && options.PaymentMeansCode != "10" && options.PaymentMeansCode != "30")
                throw new NotSupportedException("Medio de pago admitido: 1 (no definido), 10 (efectivo), 30 (transferencia).");
            if (options.PaymentMeansCode == "30") Required(options.Iban, "IBAN para transferencia");
            if (options.PaymentMeansCode != "30" && !string.IsNullOrEmpty(options.Iban))
                throw new ArgumentException("IBAN sólo se admite con transferencia.");
            var lines = invoice.InvoiceLines;
            if (lines == null || lines.Count == 0 || lines.Any(l => l == null))
                throw new ArgumentException("Se requieren líneas de factura.");
            if (lines.Select(l => l.ItemPosition).Distinct().Count() != lines.Count)
                throw new ArgumentException("Posiciones de línea duplicadas.");
            foreach (var line in lines)
            {
                Required(line.ItemName, "ItemName"); Required(line.UnitOfMeasure, "UnitOfMeasure");
                if (line.ItemPosition <= 0 || line.Quantity <= 0 || line.NetPrice < 0 || line.NetAmount < 0 || line.TaxesOutputRate <= 0 || line.TaxesOutputRate > 100)
                    throw new ArgumentException("Posición, cantidad, precio, importe o tipo de IVA no válidos.");
                if (line.TaxesOutputRateSurcharge != 0 || line.TaxesOutputAmounSurcharge != 0 || line.TaxesWithheldRate != 0 ||
                    line.TaxesWithheldAmount != 0 || line.TaxesWithheldBase != 0 || !string.IsNullOrEmpty(line.TaxesWithheldTax) ||
                    (!string.IsNullOrEmpty(line.TaxesOutputTax) && line.TaxesOutputTax != "VAT" && line.TaxesOutputTax != "IVA") ||
                    line.DiscountAmount != 0 || line.DiscountRate != 0)
                    throw new NotSupportedException("Este perfil no admite descuentos, retenciones, recargos ni impuestos distintos del IVA.");
                if (Round(line.Quantity * line.NetPrice) != line.NetAmount ||
                    (line.TaxesOutputBase != 0 && line.TaxesOutputBase != line.NetAmount) ||
                    (line.TaxesOutputAmount != 0 && line.TaxesOutputAmount != Round(line.NetAmount * line.TaxesOutputRate / 100)))
                    throw new ArgumentException("Importes de línea incoherentes con cantidad, precio o IVA.");
            }
            var groups = lines.GroupBy(l => l.TaxesOutputRate).OrderBy(g => g.Key).ToList();
            var net = lines.Sum(l => l.NetAmount);
            var tax = groups.Sum(g => Round(g.Sum(l => l.NetAmount) * g.Key / 100));
            if (invoice.TaxItems != null && invoice.TaxItems.Count > 0)
            {
                if (invoice.TaxItems.Count != groups.Count || invoice.TaxItems.Any(t => t == null || t.TaxClass != "TO" ||
                    (t.Tax != "VAT" && t.Tax != "IVA") || t.TaxRateSurcharge != 0 || t.TaxAmountSurcharge != 0 ||
                    !string.IsNullOrEmpty(t.TaxException) || (!string.IsNullOrEmpty(t.TaxScheme) && t.TaxScheme != "01") ||
                    !string.IsNullOrEmpty(t.TaxType)))
                    throw new NotSupportedException("Desglose fiscal no compatible con el perfil IVA general.");
                foreach (var g in groups)
                {
                    var matching = invoice.TaxItems.Where(t => t.TaxRate == g.Key).ToList();
                    if (matching.Count != 1 || matching[0].TaxBase != g.Sum(l => l.NetAmount) ||
                        matching[0].TaxAmount != Round(g.Sum(l => l.NetAmount) * g.Key / 100))
                        throw new ArgumentException("TaxItems no coincide con las líneas.");
                }
            }
            var root = new XElement(_Invoice + "Invoice", new XAttribute(XNamespace.Xmlns + "cbc", _Cbc), new XAttribute(XNamespace.Xmlns + "cac", _Cac),
                Basic("CustomizationID", "urn:cen.eu:en16931:2026#conformant#urn:aeat.es:spfe:1.0.0:extended"),
                Basic("ProfileID", "urn:aeat:names:specification:schema:profile:B2B"), Basic("ID", invoice.InvoiceID),
                Basic("CopyIndicator", options.IsCopy ? "true" : "false"), Basic("IssueDate", invoice.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Basic("DueDate", invoice.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), Basic("InvoiceTypeCode", "380"));
            if (invoice.OperationDate.HasValue) root.Add(Basic("TaxPointDate", invoice.OperationDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            root.Add(new XElement(_Cbc + "DocumentCurrencyCode", new XAttribute("listID", "ISO 4217 Alpha"), "EUR"));
            if (!string.IsNullOrEmpty(invoice.Text)) root.Add(new XElement(_Cac + "Annotation", Basic("AnnotationContent", invoice.Text)));
            root.Add(Party("AccountingSupplierParty", invoice.SellerID, invoice.SellerName, options.Seller));
            root.Add(Party("AccountingCustomerParty", invoice.BuyerID, invoice.BuyerName, options.Buyer));
            var payment = new XElement(_Cac + "PaymentMeans", new XElement(_Cbc + "PaymentMeansCode", new XAttribute("listID", "UN/ECE 4461"), options.PaymentMeansCode));
            if (!string.IsNullOrEmpty(options.Iban)) payment.Add(new XElement(_Cac + "PayeeFinancialAccount", new XElement(_Cbc + "ID", new XAttribute("schemeID", "IBAN"), options.Iban)));
            root.Add(payment);
            if (!string.IsNullOrEmpty(options.PaymentNote)) root.Add(new XElement(_Cac + "PaymentTerms", Basic("Note", options.PaymentNote)));
            root.Add(new XElement(_Cac + "TaxTotal", Money("TaxAmount", tax), groups.Select(g => new XElement(_Cac + "TaxSubtotal",
                Money("TaxableAmount", g.Sum(l => l.NetAmount)), Money("TaxAmount", Round(g.Sum(l => l.NetAmount) * g.Key / 100)), Category("TaxCategory", g.Key)))));
            root.Add(new XElement(_Cac + "LegalMonetaryTotal", Money("LineExtensionAmount", net), Money("TaxExclusiveAmount", net), Money("TaxInclusiveAmount", net + tax), Money("PayableAmount", net + tax)));
            foreach (var line in lines)
            {
                var item = new XElement(_Cac + "Item", Basic("Name", line.ItemName));
                if (!string.IsNullOrEmpty(line.BuyerReference)) item.Add(new XElement(_Cac + "BuyersItemIdentification", Basic("ID", line.BuyerReference)));
                if (!string.IsNullOrEmpty(line.ItemID)) item.Add(new XElement(_Cac + "SellersItemIdentification", Basic("ID", line.ItemID)));
                item.Add(Category("ClassifiedTaxCategory", line.TaxesOutputRate), new XElement(_Cac + "AdditionalItemProperty",
                    Basic("Name", "urn:aeat:names:specification:schema:lin:REGI"), Basic("Value", "01"), Basic("ValueQualifier", "IVA")));
                root.Add(new XElement(_Cac + "InvoiceLine", Basic("ID", line.ItemPosition),
                    new XElement(_Cbc + "InvoicedQuantity", new XAttribute("unitCode", line.UnitOfMeasure), Number(line.Quantity)),
                    Money("LineExtensionAmount", line.NetAmount), item, new XElement(_Cac + "Price", Money("PriceAmount", line.NetPrice))));
            }
            return UblXml.Load(root.ToString(SaveOptions.DisableFormatting));
        }

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Construye una categoría de IVA general con el tipo impositivo indicado.
        /// </summary>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <param name="rate">Porcentaje de IVA general.</param>
        /// <returns>Categoría fiscal _Soap con esquema VAT.</returns>
        private static XElement Category(string name, decimal rate) => new XElement(_Cac + name, Basic("ID", "S"), Basic("Percent", Number(rate)), new XElement(_Cac + "TaxScheme", Basic("ID", "VAT")));

        /// <summary>
        /// Construye el interlocutor UBL con domicilio nacional, NIF y razón social coherentes con la factura.
        /// </summary>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <param name="nif">Identificador fiscal del interlocutor.</param>
        /// <param name="legalName">Razón social que consta en la factura.</param>
        /// <param name="address">Datos del domicilio del interlocutor.</param>
        /// <returns>Elemento XML del interlocutor.</returns>
        private static XElement Party(string name, string nif, string legalName, Party address)
        {
            if (address == null)
                throw new ArgumentException("Falta el domicilio de " + name);
            Required(address.Address, "Address"); Required(address.City, "City"); Required(address.PostalCode, "PostalCode");
            Required(address.Region, "Region");
            if (address.CountryID != "ES")
                throw new NotSupportedException("Este perfil requiere domicilios ES.");
            if ((!string.IsNullOrEmpty(address.TaxID) && address.TaxID != nif) || (!string.IsNullOrEmpty(address.PartyName) && address.PartyName != legalName))
                throw new ArgumentException("La identidad del domicilio no coincide con la factura.");
            var postal = new XElement(_Cac + "PostalAddress", Basic("StreetName", address.Address), Basic("CityName", address.City), Basic("PostalZone", address.PostalCode));
            if (!string.IsNullOrEmpty(address.Region)) postal.Add(Basic("CountrySubentity", address.Region));
            postal.Add(new XElement(_Cac + "Country", Basic("IdentificationCode", "ES")));
            return new XElement(_Cac + name, new XElement(_Cac + "Party", postal,
                new XElement(_Cac + "PartyTaxScheme", new XElement(_Cbc + "CompanyID", new XAttribute("schemeID", "FC"), nif), new XElement(_Cac + "TaxScheme", Basic("ID", "LOC"))),
                new XElement(_Cac + "PartyLegalEntity", Basic("RegistrationName", legalName), Basic("CompanyID", nif))));
        }

        #endregion

    }
}
