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
    or FITNESS FOR A PARTICULAR PURPOSE.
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
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using SPFE.Business.Invoice;
using SPFE.Net.Aeat;
using SPFE.Security;
using SPFE.Ubl;

namespace SPFE.Examples.Preproduction
{

    /// <summary>
    /// Ejecutable de prueba que serializa, firma, valida y remite una factura al entorno PRE mediante un certificado de Windows.
    /// </summary>
    internal static class Program
    {
        #region Métodos Privados Estáticos

        /// <summary>
        /// Ejecuta la operación solicitada sobre una factura de prueba y conserva los artefactos generados.
        /// </summary>
        /// <param name="args">Ruta de configuración, carpeta de salida, operación y, cuando procede, huella y almacén.</param>
        /// <returns>Código de salida: 0 correcto, 1 error técnico, 2 uso incorrecto, 3 validación rechazada, 4 envío no aceptado.</returns>
        private static async Task<int> Main(string[] args)
        {
            try
            {
                if (args.Length != 3 && args.Length != 5)
                {
                    Console.Error.WriteLine("Uso: config.xml carpeta-salida serialize|sign|validate|send [huella CurrentUser|LocalMachine]");
                    return 2;
                }
                var mode = args[2];
                if (!new[] { "serialize", "sign", "validate", "send" }.Contains(mode))
                    throw new ArgumentException("Operación no admitida.");
                if (mode != "serialize" && args.Length != 5)
                    throw new ArgumentException("Indique la huella y el almacén del certificado.");
                if (Directory.Exists(args[1]))
                    throw new IOException("Utilice una carpeta de salida nueva para conservar los resultados anteriores.");
                var config = XElement.Parse(UblXml.Load(File.ReadAllText(args[0])).OuterXml);
                bool network = mode == "validate" || mode == "send";
                if (network && (string)config.Attribute("LiveTest") != "true")
                    throw new InvalidOperationException("Configure datos autorizados y LiveTest=true para operar en PRE.");
                var seller = config.Element("Seller"); var buyer = config.Element("Buyer");
                var quantity = Decimal(config, "Quantity"); var price = Decimal(config, "UnitPrice");
                var invoice = new Invoice(Value(config, "Number"), DateTime.ParseExact(Value(config, "IssueDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture), Value(seller, "Nif"))
                {
                    SellerName = Value(seller, "Name"),
                    BuyerID = Value(buyer, "Nif"),
                    BuyerName = Value(buyer, "Name"),
                    CurrencyID = "EUR",
                    InvoiceType = "380",
                    DueDate = DateTime.ParseExact(Value(config, "DueDate"), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Text = "PRUEBA DE INTEGRACIÓN EN PREPRODUCCIÓN",
                    InvoiceLines = new List<InvoiceLine> { new InvoiceLine { ItemPosition = 1, ItemName = Value(config, "Description"),
                        Quantity = quantity, UnitOfMeasure = "C62", NetPrice = price, NetAmount = Math.Round(quantity * price, 2, MidpointRounding.AwayFromZero), TaxesOutputRate = Decimal(config, "VatRate") } }
                };
                var xml = UblInvoiceSerializer.Serialize(invoice, new UblInvoiceOptions
                {
                    Seller = Address(seller),
                    Buyer = Address(buyer),
                    PaymentMeansCode = Value(config, "PaymentMeansCode"),
                    Iban = (string)config.Element("Iban")
                });
                Directory.CreateDirectory(args[1]);
                File.WriteAllBytes(Path.Combine(args[1], "invoice.ubl.xml"), UblXml.ToUtf8(xml));
                if (mode == "serialize") { Console.WriteLine("UBL serializado."); return 0; }
                StoreLocation location;
                if (!Enum.TryParse(args[4], out location) || !Enum.IsDefined(typeof(StoreLocation), location))
                    throw new ArgumentException("Almacén no admitido.");
                using (var certificate = CertificateStore.Find(args[3], location))
                {
                    if (network && certificate.Subject.IndexOf(invoice.SellerID, StringComparison.OrdinalIgnoreCase) < 0)
                        throw new InvalidOperationException("Este ejemplo de envío en nombre propio exige que el NIF del emisor figure en el certificado.");
                    var signed = UblDocumentSigner.Sign(xml, certificate);
                    var signedBytes = UblXml.ToUtf8(signed);
                    File.WriteAllBytes(Path.Combine(args[1], "invoice.signed.xml"), signedBytes);
                    if (!UblDocumentSigner.Verify(UblXml.Load(Encoding.UTF8.GetString(signedBytes)), certificate))
                        throw new InvalidOperationException("No se pudo verificar el XML guardado.");
                    File.WriteAllText(Path.Combine(args[1], "signature.txt"), "XMLDSig RSA-SHA256 verificada tras guardar.\nCertificado: " + certificate.Thumbprint + "\nSin validación de confianza/revocación ni sello de tiempo.\n", new UTF8Encoding(false));
                    Console.WriteLine("UBL firmado; firma verificada después de serializar.");
                    if (!network)
                        return 0;
                    using (var client = new AeatTestClient(certificate))
                    {
                        var validation = await client.ValidateAsync(signed);
                        SaveResponse(args[1], "validation", validation);
                        if (!validation.Accepted) { Console.Error.WriteLine("Validación no aceptada: " + validation.Fault + " " + validation.Description); return 3; }
                        if (mode == "validate")
                            return 0;
                        // Registro previo al POST: un fallo de transporte no permite inferir si se registró la factura.
                        File.WriteAllText(Path.Combine(args[1], "send-attempt.txt"), DateTimeOffset.UtcNow.ToString("O") + "\n" + invoice + "\n", new UTF8Encoding(false));
                        var response = await client.SendAsync(signed, invoice.SellerID);
                        SaveResponse(args[1], "send", response);
                        Console.WriteLine(response.Accepted ? "Factura aceptada en PRE." : "Envío no aceptado: " + response.Fault + " " + response.Description);
                        return response.Accepted ? 0 : 4;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                Console.Error.WriteLine("No se reintenta automáticamente. Si existe send-attempt.txt sin acuse, compruebe el estado en la AEAT antes de repetir.");
                return 1;
            }
        }

        /// <summary>
        /// Guarda el cuerpo original y un resumen legible del resultado de la AEAT.
        /// </summary>
        /// <param name="directory">Carpeta de resultados de la ejecución.</param>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <param name="response">Resultado HTTP y de negocio devuelto por el cliente AEAT.</param>
        private static void SaveResponse(string directory, string name, AeatResponse response)
        {
            File.WriteAllBytes(Path.Combine(directory, name + ".response"), response.RawBody);
            var report = new StringBuilder().AppendLine("HTTP: " + response.HttpStatus).AppendLine("Content-Type: " + response.ContentType)
                .AppendLine("MessageId: " + response.RequestMessageId).AppendLine("Acuse: " + response.ReceiptId)
                .AppendLine("Código: " + response.ResponseCode).AppendLine("Aceptada: " + response.Accepted)
                .AppendLine("Descripción: " + response.Description).AppendLine("Error: " + response.Fault);
            foreach (var invoice in response.Invoices) report.AppendLine(invoice.InvoiceId + " | " + invoice.Code + " | " + invoice.Description + " | " + invoice.Locator);
            File.WriteAllText(Path.Combine(directory, name + ".txt"), report.ToString(), new UTF8Encoding(false));
        }

        /// <summary>
        /// Obtiene un campo obligatorio de la configuración XML.
        /// </summary>
        /// <param name="element">Elemento de configuración del que se obtiene el dato.</param>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <returns>Contenido textual no vacío del campo.</returns>
        private static string Value(XElement element, string name)
        {
            var value = (string)element?.Element(name);
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Falta " + name + " en la configuración.");
            return value;
        }

        /// <summary>
        /// Lee un campo decimal utilizando cultura invariable.
        /// </summary>
        /// <param name="element">Elemento de configuración del que se obtiene el dato.</param>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <returns>Valor numérico del campo de configuración.</returns>
        private static decimal Decimal(XElement element, string name) => decimal.Parse(Value(element, name), CultureInfo.InvariantCulture);

        /// <summary>
        /// Construye el domicilio de un interlocutor a partir de la configuración.
        /// </summary>
        /// <param name="element">Elemento de configuración del que se obtiene el dato.</param>
        /// <returns>Interlocutor con dirección, ciudad, código postal y país.</returns>
        private static Party Address(XElement element) => new Party
        {
            Address = Value(element, "Address"),
            City = Value(element, "City"),
            PostalCode = Value(element, "PostalCode"),
            Region = Value(element, "Region"),
            CountryID = Value(element, "Country")
        };

        #endregion

    }
}
