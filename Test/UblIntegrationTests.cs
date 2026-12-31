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

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SPFE.Business.Invoice;
using SPFE.Net.Aeat;
using SPFE.Security;
using SPFE.Ubl;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace SPFE.Test
{

    /// <summary>
    /// Pruebas locales de serialización UBL, firma XMLDSig e interoperabilidad del transporte simulado. No envían datos a la AEAT.
    /// </summary>
    [TestClass]
    public class UblIntegrationTests
    {
        #region Variables Privadas Estáticos

        /// <summary>
        /// Espacios de nombres de los componentes UBL utilizados al construir o leer el documento.
        /// </summary>
        private static readonly XNamespace _Cbc = UblXml.Cbc, _Cac = UblXml.Cac;

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Crea una factura con identidades ficticias para pruebas locales.
        /// </summary>
        /// <returns>Factura de una línea con base 1 EUR e IVA 21 %.</returns>
        private static Invoice Invoice()
        {
            return new Invoice("TEST-UBL-001", new DateTime(2026, 12, 31), "B12345678")
            {
                SellerName = "Emisor de prueba",
                BuyerID = "B87654321",
                BuyerName = "Destinatario de prueba",
                CurrencyID = "EUR",
                InvoiceType = "380",
                DueDate = new DateTime(2027, 1, 31),
                Text = "Nota de prueba UBL 2.5",
                InvoiceLines = new List<InvoiceLine> { new InvoiceLine
                { ItemPosition = 1, ItemName = "Servicio & prueba <UBL>", Quantity = 1, UnitOfMeasure = "C62", NetPrice = 1, NetAmount = 1, TaxesOutputRate = 21 } }
            };
        }

        /// <summary>
        /// Crea domicilios ficticios para pruebas locales de serialización.
        /// </summary>
        /// <returns>Opciones UBL independientes del contrato JSON.</returns>
        private static UblInvoiceOptions Options() => new UblInvoiceOptions
        {
            PaymentMeansCode = "10",
            Seller = new Party { Address = "Calle de prueba 1", City = "Madrid", PostalCode = "28001", Region = "MADRID", CountryID = "ES" },
            Buyer = new Party { Address = "Calle de prueba 2", City = "Madrid", PostalCode = "28002", Region = "MADRID", CountryID = "ES" }
        };

        /// <summary>
        /// Valida el documento contra los XSD normativos UBL 2.5 incluidos en las pruebas.
        /// </summary>
        /// <param name="doc">Documento que se validará contra los esquemas locales.</param>
        private static void ValidateSchema(XmlDocument doc)
        {
            var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
            schemas.Add(UblXml.InvoiceNamespace, Path.Combine(AppContext.BaseDirectory, "Fixtures", "Ubl25", "maindoc", "UBL-Invoice-2.5.xsd"));
            schemas.Compile();
            doc.Schemas = schemas;
            doc.Validate((sender, args) => Assert.Fail(args.Message));
        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Comprueba esquema UBL, importes invariantes, escape XML y codificación UTF-8 sin BOM.
        /// </summary>
        [TestMethod]
        public void SerializesUbl25WithInvariantAmountsAndEscapedText()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-ES");
                var doc = UblInvoiceSerializer.Serialize(Invoice(), Options());
                ValidateSchema(doc);
                var root = XElement.Parse(doc.OuterXml);
                Assert.AreEqual("1.21", root.Element(_Cac + "LegalMonetaryTotal").Element(_Cbc + "PayableAmount").Value);
                Assert.AreEqual("S", root.Element(_Cac + "TaxTotal").Element(_Cac + "TaxSubtotal").Element(_Cac + "TaxCategory").Element(_Cbc + "ID").Value);
                Assert.AreEqual("Servicio & prueba <UBL>", root.Element(_Cac + "InvoiceLine").Element(_Cac + "Item").Element(_Cbc + "Name").Value);
                Assert.IsFalse(UblXml.ToUtf8(doc).Take(3).SequenceEqual(new byte[] { 239, 187, 191 }));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        /// <summary>
        /// Comprueba agrupación del IVA por tipo y rechazo de importes incoherentes o impuestos no implementados.
        /// </summary>
        [TestMethod]
        public void GroupsVatAndRejectsInconsistentAmountsOrUnsupportedTaxes()
        {
            var invoice = Invoice();
            invoice.InvoiceLines.Add(new InvoiceLine { ItemPosition = 2, ItemName = "Segundo", Quantity = 3, UnitOfMeasure = "C62", NetPrice = 0.33m, NetAmount = 0.99m, TaxesOutputRate = 10 });
            var root = XElement.Parse(UblInvoiceSerializer.Serialize(invoice, Options()).OuterXml);
            Assert.AreEqual("2.30", decimal.Parse(root.Element(_Cac + "LegalMonetaryTotal").Element(_Cbc + "PayableAmount").Value, CultureInfo.InvariantCulture).ToString("F2", CultureInfo.InvariantCulture));
            Assert.AreEqual(2, root.Element(_Cac + "TaxTotal").Elements(_Cac + "TaxSubtotal").Count());
            invoice.InvoiceLines[0].NetAmount = 2;
            Assert.ThrowsException<ArgumentException>(() => UblInvoiceSerializer.Serialize(invoice, Options()));
            invoice.InvoiceLines[0].NetAmount = 1;
            invoice.InvoiceLines[0].TaxesWithheldRate = 15;
            Assert.ThrowsException<NotSupportedException>(() => UblInvoiceSerializer.Serialize(invoice, Options()));
        }

        /// <summary>
        /// Comprueba que el medio de pago es obligatorio y que la transferencia exige IBAN y lo serializa.
        /// </summary>
        [TestMethod]
        public void RequiresPaymentMeansAndIbanForTransfer()
        {
            var options = Options();
            options.PaymentMeansCode = null;
            Assert.ThrowsException<ArgumentException>(() => UblInvoiceSerializer.Serialize(Invoice(), options));
            options.PaymentMeansCode = "30";
            Assert.ThrowsException<ArgumentException>(() => UblInvoiceSerializer.Serialize(Invoice(), options));
            options.Iban = "ES9121000418450200051332";
            var doc = UblInvoiceSerializer.Serialize(Invoice(), options);
            ValidateSchema(doc);
            var payment = XElement.Parse(doc.OuterXml).Element(_Cac + "PaymentMeans");
            Assert.AreEqual("30", payment.Element(_Cbc + "PaymentMeansCode").Value);
            Assert.AreEqual(options.Iban, payment.Element(_Cac + "PayeeFinancialAccount").Element(_Cbc + "ID").Value);
        }

        /// <summary>
        /// Comprueba firma con certificado temporal, persistencia, esquema y conservación del documento original.
        /// </summary>
        [TestMethod]
        public void SignsAndVerifiesSavedUblWithEphemeralCertificate()
        {
            using (var rsa = RSA.Create(2048))
            {
                var request = new CertificateRequest("CN=SPFE local test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using (var certificate = request.CreateSelfSigned(DateTimeOffset.Now.AddMinutes(-1), DateTimeOffset.Now.AddHours(1)))
                {
                    var original = UblInvoiceSerializer.Serialize(Invoice(), Options());
                    var signed = UblDocumentSigner.Sign(original, certificate);
                    var reloaded = UblXml.Load(Encoding.UTF8.GetString(UblXml.ToUtf8(signed)));
                    Assert.IsTrue(UblDocumentSigner.Verify(reloaded, certificate));
                    ValidateSchema(reloaded);
                    Assert.AreEqual(0, original.GetElementsByTagName("Signature", "http://www.w3.org/2000/09/xmldsig#").Count);
                    Assert.ThrowsException<InvalidOperationException>(() => UblDocumentSigner.Sign(signed, certificate));
                }
            }
        }

        /// <summary>
        /// Comprueba que el lector XML rechaza declaraciones DTD.
        /// </summary>
        [TestMethod]
        public void RejectsDtd()
        {
            Assert.ThrowsException<XmlException>(() => UblXml.Load("<!DOCTYPE Invoice [<!ENTITY x 'test'>]><Invoice>&x;</Invoice>"));
        }

        /// <summary>
        /// Comprueba endpoint PRE, cabecera ebMS, referencias MIME y aceptación del acuse correlacionado.
        /// </summary>
        /// <returns>Tarea que completa la comprobación del transporte simulado.</returns>
        [TestMethod]
        public async Task SendsMultipartAndReadsCorrelatedAcceptance()
        {
            using (var handler = new StubHandler(async request =>
            {
                Assert.AreEqual("https://prewww1.aeat.es/wlpl/SPFE-FACT/ws/SendInvoiceSOAP", request.RequestUri.AbsoluteUri);
                Assert.AreEqual("multipart/related", request.Content.Headers.ContentType.MediaType);
                var multipart = (MultipartContent)request.Content;
                var parts = multipart.ToArray();
                Assert.AreEqual(2, parts.Length);
                var soap = XElement.Parse(await parts[0].ReadAsStringAsync());
                XNamespace eb = "http://docs.oasis-open.org/ebxml-msg/ebms/v3.0/ns/core/200704/";
                var messageId = soap.Descendants(eb + "MessageId").Single().Value;
                Assert.AreEqual("SUBMITINVOICE", soap.Descendants(eb + "Action").Single().Value);
                Assert.AreEqual("cid:" + parts[1].Headers.GetValues("Content-ID").Single().Trim('<', '>'), (string)soap.Descendants(eb + "PartInfo").Single().Attribute("href"));
                var invoice = UblXml.Load(await parts[1].ReadAsStringAsync());
                ValidateSchema(invoice);
                return MultipartResponse(messageId, "200");
            }))
            using (var client = new AeatTestClient(handler))
            {
                var result = await client.SendAsync(UblInvoiceSerializer.Serialize(Invoice(), Options()), "B12345678");
                Assert.IsTrue(result.Accepted, result.Fault);
                Assert.AreEqual("localizador", result.Invoices.Single().Locator);
                Assert.AreEqual(1, handler.Calls);
            }
        }

        /// <summary>
        /// Comprueba que una respuesta HTTP 200 con rechazo de negocio no se considera aceptada.
        /// </summary>
        /// <returns>Tarea que completa la prueba del rechazo de negocio.</returns>
        [TestMethod]
        public async Task Http200WithBusinessRejectionIsNotAccepted()
        {
            using (var handler = new StubHandler(request => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("<s:Envelope xmlns:s='http://www.w3.org/2003/05/soap-envelope'><s:Body>" + Status("400") + "</s:Body></s:Envelope>", Encoding.UTF8, "application/soap+xml") })))
            using (var client = new AeatTestClient(handler))
            {
                var result = await client.ValidateAsync(UblInvoiceSerializer.Serialize(Invoice(), Options()));
                Assert.IsFalse(result.Accepted);
                Assert.AreEqual("400", result.Invoices.Single().Code);
            }
        }

        /// <summary>
        /// Comprueba que un SOAP Fault y un acuse no correlacionado nunca se consideran aceptaciones.
        /// </summary>
        /// <returns>Tarea que completa las comprobaciones del acuse.</returns>
        [TestMethod]
        public async Task SoapFaultAndUncorrelatedResponseDoNotPass()
        {
            using (var handler = new StubHandler(request => Task.FromResult(MultipartResponse("otro-mensaje", "200"))))
            using (var client = new AeatTestClient(handler))
            {
                var response = await client.SendAsync(UblInvoiceSerializer.Serialize(Invoice(), Options()), "B12345678");
                Assert.IsFalse(response.Accepted); Assert.IsNotNull(response.Fault);
            }
            var fault = AeatResponse.Parse(500, "application/soap+xml", Encoding.UTF8.GetBytes("<s:Envelope xmlns:s='http://www.w3.org/2003/05/soap-envelope'><s:Body><s:Fault><s:Code><s:Value>s:Sender</s:Value></s:Code><s:Reason><s:Text>Petición inválida</s:Text></s:Reason></s:Fault></s:Body></s:Envelope>"), null, "TEST-UBL-001");
            Assert.IsFalse(fault.Accepted); StringAssert.Contains(fault.Fault, "Petición inválida");
        }

        /// <summary>
        /// Comprueba que se conservan todos los errores de una misma factura en el ejemplo oficial de validación AEAT.
        /// </summary>
        [TestMethod]
        public void ReadsAllErrorsFromOfficialAeatValidationExample()
        {
            var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Aeat", "ValidationErrors.xml"));
            var response = AeatResponse.Parse(200, "application/soap+xml", bytes, null, "CLASEA00000182");
            Assert.IsFalse(response.Accepted);
            Assert.IsNull(response.Fault);
            Assert.AreEqual(4, response.Invoices.Count);
            Assert.AreEqual("SPFE-CORE-18", response.Invoices[0].Code);
            Assert.AreEqual("SPFE-REPR-01", response.Invoices[3].Code);
        }

        /// <summary>
        /// Comprueba que una respuesta MIME interrumpida no se considera un acuse válido.
        /// </summary>
        /// <returns>Tarea que completa la lectura de la respuesta simulada.</returns>
        [TestMethod]
        public async Task RejectsTruncatedMimeResponse()
        {
            using (var message = MultipartResponse("request-id", "200"))
            {
                var body = await message.Content.ReadAsStringAsync();
                body = body.Replace("--response_boundary--", "");
                var response = AeatResponse.Parse(200, message.Content.Headers.ContentType.ToString(), Encoding.UTF8.GetBytes(body), "request-id", "TEST-UBL-001");
                Assert.IsFalse(response.Accepted);
                StringAssert.Contains(response.Fault, "delimitador final");
            }
        }

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Construye un DocumentStatus simulado para una factura de prueba.
        /// </summary>
        /// <param name="code">Código de negocio que se incluirá en el acuse simulado.</param>
        /// <returns>XML del acuse con el código indicado.</returns>
        private static string Status(string code) => "<DocumentStatus xmlns='urn:oasis:names:specification:ubl:schema:xsd:DocumentStatus-2' xmlns:cac='" + _Cac + "' xmlns:cbc='" + _Cbc + "'><cbc:ID>acuse</cbc:ID><cac:DocumentResponse><cac:Response><cbc:ResponseCode>" + code + "</cbc:ResponseCode><cbc:Description>Resultado</cbc:Description></cac:Response><cac:DocumentReference><cbc:ID>TEST-UBL-001</cbc:ID><cbc:ReferencedDocumentInternalAddress>localizador</cbc:ReferencedDocumentInternalAddress><cbc:DocumentStatusCode>" + code + "</cbc:DocumentStatusCode></cac:DocumentReference></cac:DocumentResponse></DocumentStatus>";

        /// <summary>
        /// Construye una respuesta MIME simulada con un DocumentStatus codificado en Base64.
        /// </summary>
        /// <param name="messageId">Identificador del mensaje ebMS esperado; nulo para validación sin ebMS.</param>
        /// <param name="code">Código de negocio que se incluirá en el acuse simulado.</param>
        /// <returns>Respuesta HTTP que el cliente de prueba debe liberar.</returns>
        private static HttpResponseMessage MultipartResponse(string messageId, string code)
        {
            var content = new MultipartContent("related", "response_boundary");
            content.Headers.ContentType.Parameters.Add(new System.Net.Http.Headers.NameValueHeaderValue("start", "\"<root>\""));
            var soap = new StringContent("<s:Envelope xmlns:s='http://www.w3.org/2003/05/soap-envelope' xmlns:eb='http://docs.oasis-open.org/ebxml-msg/ebms/v3.0/ns/core/200704/'><s:Header><eb:Messaging><eb:UserMessage><eb:MessageInfo><eb:RefToMessageId>" + messageId + "</eb:RefToMessageId></eb:MessageInfo><eb:PayloadInfo><eb:PartInfo href='cid:status'/></eb:PayloadInfo></eb:UserMessage></eb:Messaging></s:Header><s:Body/></s:Envelope>", Encoding.UTF8, "application/soap+xml");
            soap.Headers.Add("Content-ID", "<root>"); content.Add(soap);
            var status = new StringContent(Convert.ToBase64String(Encoding.UTF8.GetBytes(Status(code))), Encoding.ASCII, "application/xml");
            status.Headers.Add("Content-ID", "<status>"); status.Headers.Add("Content-Transfer-Encoding", "base64"); content.Add(status);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }

        #endregion

        #region Clases Privadas Anidadas

        /// <summary>
        /// Transporte HTTP simulado que permite inspeccionar peticiones y devolver respuestas controladas.
        /// </summary>
        private sealed class StubHandler : HttpMessageHandler
        {
            #region Variables Privadas de Instancia

            /// <summary>
            /// Función de respuesta utilizada por el transporte simulado.
            /// </summary>
            private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _Send;

            #endregion

            #region Propiedades Públicas de Instancia

            /// <summary>
            /// Número de peticiones recibidas por el transporte simulado.
            /// </summary>
            public int Calls { get; private set; }

            #endregion

            #region Constructores de Instancia

            /// <summary>
            /// Inicializa el transporte simulado con una función de respuesta.
            /// </summary>
            /// <param name="send">Función que recibe la petición simulada y genera la respuesta.</param>
            public StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) { _Send = send; }

            #endregion

            #region Métodos Protegidos de Instancia

            /// <summary>
            /// Registra una llamada y delega la respuesta en la función del transporte simulado.
            /// </summary>
            /// <param name="request">Petición HTTP recibida por el transporte simulado.</param>
            /// <param name="cancellationToken">Señal de cancelación proporcionada por el llamante.</param>
            /// <returns>Respuesta simulada de la petición.</returns>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            { Calls++; return _Send(request); }

            #endregion

        }

        #endregion

    }
}
