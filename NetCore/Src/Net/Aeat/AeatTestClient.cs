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
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using SPFE.Ubl;

namespace SPFE.Net.Aeat
{

    /// <summary>
    /// Cliente para una factura por petición, exclusivamente en preproducción AEAT. Sin redirecciones ni reintentos automáticos.
    /// </summary>
    public sealed class AeatTestClient : IDisposable
    {
        #region Variables Privadas de Instancia

        /// <summary>
        /// Cliente HTTP propietario del transporte y de su tiempo máximo de espera.
        /// </summary>
        private readonly HttpClient _Client;

        /// <summary>
        /// Origen HTTPS fijo del entorno de preproducción, seleccionado según el tipo de certificado.
        /// </summary>
        private readonly string _Origin;

        #endregion

        #region Variables Privadas Estáticos

        /// <summary>
        /// Tamaño máximo permitido para una factura serializada: 5 MB.
        /// </summary>
        private const int MaxInvoiceBytes = 5 * 1024 * 1024;

        /// <summary>
        /// Límite local de lectura de respuestas para evitar consumo de memoria no acotado: 16 MB.
        /// </summary>
        private const int MaxResponseBytes = 16 * 1024 * 1024;

        /// <summary>
        /// Espacio de nombres del sobre SOAP 1.2.
        /// </summary>
        private static readonly XNamespace _Soap = "http://www.w3.org/2003/05/soap-envelope";

        /// <summary>
        /// Espacio de nombres de la cabecera de mensajería ebMS 3.0.
        /// </summary>
        private static readonly XNamespace _Ebms = "http://docs.oasis-open.org/ebxml-msg/ebms/v3.0/ns/core/200704/";

        #endregion

        #region Constructores de Instancia

        /// <summary>
        /// Inicializa el transporte para el entorno PRE y establece un tiempo de espera de 90 segundos.
        /// </summary>
        /// <param name="certificate">Certificado vigente, con clave privada accesible, utilizado para la autenticación mutua HTTPS.</param>
        /// <param name="sealCertificate">true para usar el dominio PRE de certificados de sello; false para certificados de persona o representante.</param>
        public AeatTestClient(X509Certificate2 certificate, bool sealCertificate = false)
        {
            if (certificate == null || !certificate.HasPrivateKey)
                throw new ArgumentException("Se necesita certificado con clave privada.");
            if (DateTime.Now < certificate.NotBefore || DateTime.Now > certificate.NotAfter)
                throw new ArgumentException("Certificado fuera de vigencia.");
#if NET461
            var handler = new WebRequestHandler
            {
                AllowAutoRedirect = false,
                ClientCertificateOptions = ClientCertificateOption.Manual
            };
#else
            var handler = new HttpClientHandler { AllowAutoRedirect = false, ClientCertificateOptions = ClientCertificateOption.Manual };
#endif
            handler.ClientCertificates.Add(certificate);
            _Client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
            _Origin = sealCertificate ? "https://prewww10.aeat.es" : "https://prewww1.aeat.es";
        }

        /// <summary>
        /// Inicializa el transporte para el entorno PRE y establece un tiempo de espera de 90 segundos.
        /// </summary>
        /// <param name="handler">Transporte HTTP simulado, cuya propiedad se transfiere al cliente.</param>
        internal AeatTestClient(HttpMessageHandler handler)
        {
            _Client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
            _Origin = "https://prewww1.aeat.es";
        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Solicita la validación previa de una factura en el servicio SOAP exclusivo de preproducción.
        /// </summary>
        /// <param name="invoice">Documento XML UBL Invoice que se transmitirá, conservando su firma si la contiene.</param>
        /// <param name="cancellationToken">Señal de cancelación proporcionada por el llamante.</param>
        /// <returns>Acuse de validación de negocio; un HTTP correcto no implica aceptación.</returns>
        public Task<AeatResponse> ValidateAsync(XmlDocument invoice, CancellationToken cancellationToken = default(CancellationToken))
        {
            InvoiceBytes(invoice);
            var envelope = "<s:Envelope xmlns:s=\"" + _Soap.NamespaceName + "\"><s:Body>" +
                invoice.DocumentElement.OuterXml + "</s:Body></s:Envelope>";
            return ExecuteAsync("ValidationInvoice", Soap(Encoding.UTF8.GetBytes(envelope), "ValidationInvoice"), null, InvoiceId(invoice), cancellationToken);
        }

        /// <summary>
        /// Envía una factura al entorno PRE dentro de un mensaje ebMS con adjunto MIME. No reintenta la petición.
        /// </summary>
        /// <param name="invoice">Documento XML UBL Invoice que se transmitirá, conservando su firma si la contiene.</param>
        /// <param name="senderNif">NIF del remitente titular del certificado de transporte.</param>
        /// <param name="cancellationToken">Señal de cancelación proporcionada por el llamante.</param>
        /// <returns>Acuse de envío correlacionado con el mensaje y número de factura.</returns>
        public Task<AeatResponse> SendAsync(XmlDocument invoice, string senderNif, CancellationToken cancellationToken = default(CancellationToken))
        {
            var bytes = InvoiceBytes(invoice);
            if (string.IsNullOrWhiteSpace(senderNif))
                throw new ArgumentException("Indique el NIF del remitente certificado.");
            var messageId = Guid.NewGuid().ToString("D") + "@spfe";
            var attachmentId = Guid.NewGuid().ToString("N") + "@invoice";
            var rootId = Guid.NewGuid().ToString("N") + "@soap";
            var envelope = new XElement(_Soap + "Envelope", new XAttribute(XNamespace.Xmlns + "s", _Soap), new XAttribute(XNamespace.Xmlns + "eb", _Ebms),
                new XElement(_Soap + "Header", new XElement(_Ebms + "Messaging", new XElement(_Ebms + "UserMessage",
                    new XElement(_Ebms + "MessageInfo", new XElement(_Ebms + "Timestamp", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)), new XElement(_Ebms + "MessageId", messageId)),
                    new XElement(_Ebms + "PartyInfo", Party("From", senderNif, "ebms:initiator"), Party("To", "Q2826000H", "ebms:responder")),
                    new XElement(_Ebms + "CollaborationInfo", new XElement(_Ebms + "Service", "urn:cen.eu:en16931:submitinvoice"),
                        new XElement(_Ebms + "Action", "SUBMITINVOICE"), new XElement(_Ebms + "ConversationId", Guid.NewGuid().ToString("D"))),
                    new XElement(_Ebms + "PayloadInfo", new XElement(_Ebms + "PartInfo", new XAttribute("href", "cid:" + attachmentId),
                        new XElement(_Ebms + "PartProperties", new XElement(_Ebms + "Property", new XAttribute("name", "MimeType"), "application/xml"))))))), new XElement(_Soap + "Body"));
            var multipart = new MultipartContent("related", "spfe_" + Guid.NewGuid().ToString("N"));
            multipart.Headers.ContentType.Parameters.Add(new NameValueHeaderValue("type", "\"application/soap+xml\""));
            multipart.Headers.ContentType.Parameters.Add(new NameValueHeaderValue("start", "\"<" + rootId + ">\""));
            var soap = Soap(Encoding.UTF8.GetBytes(envelope.ToString(SaveOptions.DisableFormatting)), "SendInvoice");
            soap.Headers.Add("Content-ID", "<" + rootId + ">");
            multipart.Add(soap);
            var attachment = new ByteArrayContent(bytes);
            attachment.Headers.ContentType = new MediaTypeHeaderValue("application/xml") { CharSet = "utf-8" };
            attachment.Headers.Add("Content-ID", "<" + attachmentId + ">");
            attachment.Headers.Add("Content-Transfer-Encoding", "binary");
            multipart.Add(attachment);
            return ExecuteAsync("SendInvoice", multipart, messageId, InvoiceId(invoice), cancellationToken);
        }

        #endregion

        #region Métodos Privados de Instancia

        /// <summary>
        /// Ejecuta un único POST y lee la respuesta con límite de tamaño y tiempo de espera.
        /// </summary>
        /// <param name="operation">Nombre de la operación definida en el WSDL.</param>
        /// <param name="content">Contenido HTTP cuya propiedad se transfiere a la petición.</param>
        /// <param name="messageId">Identificador del mensaje ebMS esperado; nulo para validación sin ebMS.</param>
        /// <param name="invoiceId">Número de factura que debe identificar el acuse.</param>
        /// <param name="cancellationToken">Señal de cancelación proporcionada por el llamante.</param>
        /// <returns>Acuse interpretado con estado HTTP y cuerpo original.</returns>
        private async Task<AeatResponse> ExecuteAsync(string operation, HttpContent content, string messageId, string invoiceId, CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Post, _Origin + "/wlpl/SPFE-FACT/ws/" + operation + "SOAP") { Content = content })
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(90));
                using (var response = await _Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false))
                {
                    if (response.Content.Headers.ContentLength > MaxResponseBytes)
                        throw new InvalidDataException("Respuesta demasiado grande.");
                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var memory = new MemoryStream())
                    {
                        var buffer = new byte[8192];
                        int count;
                        while ((count = await stream.ReadAsync(buffer, 0, buffer.Length, deadline.Token).ConfigureAwait(false)) != 0)
                        {
                            if (memory.Length + count > MaxResponseBytes)
                                throw new InvalidDataException("Respuesta demasiado grande.");
                            memory.Write(buffer, 0, count);
                        }
                        return AeatResponse.Parse((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream", memory.ToArray(), messageId, invoiceId);
                    }
                }
            }
        }

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Comprueba la raíz UBL y el límite de tamaño de la factura serializada.
        /// </summary>
        /// <param name="invoice">Documento XML UBL Invoice que se transmitirá, conservando su firma si la contiene.</param>
        /// <returns>Bytes UTF-8 de la factura que se enviará.</returns>
        private static byte[] InvoiceBytes(XmlDocument invoice)
        {
            UblXml.RequireInvoice(invoice);
            var bytes = UblXml.ToUtf8(invoice);
            if (bytes.Length > MaxInvoiceBytes)
                throw new ArgumentException("La factura supera 5 MB.");
            return bytes;
        }

        /// <summary>
        /// Obtiene el identificador de factura directamente de la raíz UBL.
        /// </summary>
        /// <param name="invoice">Documento XML UBL Invoice que se transmitirá, conservando su firma si la contiene.</param>
        /// <returns>Identificador no vacío y único dentro de la raíz.</returns>
        private static string InvoiceId(XmlDocument invoice)
        {
            var ns = new XmlNamespaceManager(invoice.NameTable); ns.AddNamespace("cbc", UblXml.Cbc);
            var nodes = invoice.DocumentElement.SelectNodes("cbc:ID", ns);
            if (nodes.Count != 1 || string.IsNullOrWhiteSpace(nodes[0].InnerText))
                throw new ArgumentException("Falta el identificador de factura.");
            return nodes[0].InnerText;
        }

        /// <summary>
        /// Construye el contenido SOAP 1.2 con la acción declarada en el WSDL de la AEAT.
        /// </summary>
        /// <param name="bytes">Bytes del documento o respuesta.</param>
        /// <param name="operation">Nombre de la operación definida en el WSDL.</param>
        /// <returns>Contenido HTTP del sobre SOAP; el propietario debe liberarlo.</returns>
        private static ByteArrayContent Soap(byte[] bytes, string operation)
        {
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/soap+xml") { CharSet = "utf-8" };
            content.Headers.ContentType.Parameters.Add(new NameValueHeaderValue("action", "\"https://www.agenciatributaria.gob.es/spfe/ns/services/" + operation + "/v1/" + operation + "\""));
            return content;
        }

        /// <summary>
        /// Construye un interlocutor de la cabecera ebMS con identificador fiscal ISO 6523 y rol.
        /// </summary>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <param name="nif">Identificador fiscal del interlocutor.</param>
        /// <param name="role">Rol ebMS del interlocutor: iniciador o receptor.</param>
        /// <returns>Elemento XML del interlocutor.</returns>
        private static XElement Party(string name, string nif, string role) => new XElement(_Ebms + name,
            new XElement(_Ebms + "PartyId", new XAttribute("type", "urn:oasis:names:tc:ebcore:partyid-type:iso6523:9920"), nif), new XElement(_Ebms + "Role", role));

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Libera el cliente HTTP y su transporte asociado.
        /// </summary>
        public void Dispose() => _Client.Dispose();

        #endregion

    }
}
