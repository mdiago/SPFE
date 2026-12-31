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
using System.Collections.Generic;
using System.Linq;
using System.Net.Mime;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SPFE.Ubl;

namespace SPFE.Net.Aeat
{

    /// <summary>
    /// Resultado de negocio devuelto por la AEAT para una factura concreta.
    /// </summary>
    public sealed class InvoiceResult
    {
        #region Propiedades Públicas de Instancia

        /// <summary>
        /// Número de serie y factura identificado en el DocumentReference del acuse.
        /// </summary>
        public string InvoiceId { get; internal set; }

        /// <summary>
        /// Código de estado de negocio de la factura; 200 indica aceptación.
        /// </summary>
        public string Code { get; internal set; }

        /// <summary>
        /// Descripción del resultado proporcionada por la AEAT.
        /// </summary>
        public string Description { get; internal set; }

        /// <summary>
        /// Localizador de recuperación devuelto por la AEAT, cuando está disponible.
        /// </summary>
        public string Locator { get; internal set; }

        #endregion

    }

    /// <summary>
    /// Acuse de validación o envío. Conserva el cuerpo original y distingue el estado HTTP del resultado de negocio.
    /// </summary>
    public sealed class AeatResponse
    {
        #region Propiedades Públicas de Instancia

        /// <summary>
        /// Código de estado HTTP de la respuesta; no determina por sí solo la aceptación de la factura.
        /// </summary>
        public int HttpStatus { get; internal set; }

        /// <summary>
        /// Cabecera Content-Type original de la respuesta, incluido el boundary de los mensajes MIME.
        /// </summary>
        public string ContentType { get; internal set; }

        /// <summary>
        /// Cuerpo de respuesta original. Puede contener información confidencial y debe almacenarse con acceso restringido.
        /// </summary>
        public byte[] RawBody { get; internal set; }

        /// <summary>
        /// Identificador del mensaje ebMS enviado. Es nulo en las peticiones de validación sin ebMS.
        /// </summary>
        public string RequestMessageId { get; internal set; }

        /// <summary>
        /// Código general de negocio del DocumentStatus; 200 correcto, 406 parcial y 400 rechazo.
        /// </summary>
        public string ResponseCode { get; private set; }

        /// <summary>
        /// Descripción del resultado proporcionada por la AEAT.
        /// </summary>
        public string Description { get; private set; }

        /// <summary>
        /// Identificador del acuse DocumentStatus emitido por la AEAT.
        /// </summary>
        public string ReceiptId { get; private set; }

        /// <summary>
        /// Error SOAP o de interpretación/correlación del acuse. Es nulo cuando la respuesta se interpreta correctamente.
        /// </summary>
        public string Fault { get; private set; }

        /// <summary>
        /// Resultados individuales de las facturas identificadas en el acuse.
        /// </summary>
        public List<InvoiceResult> Invoices { get; } = new List<InvoiceResult>();

        /// <summary>
        /// Indica aceptación únicamente cuando HTTP, acuse y todos los resultados individuales son correctos.
        /// </summary>
        public bool Accepted => HttpStatus >= 200 && HttpStatus < 300 && Fault == null && ResponseCode == "200" &&
            Invoices.Count > 0 && Invoices.All(i => i.Code == "200");

        #endregion

        #region Variables Privadas Estáticos

        /// <summary>
        /// Espacios de nombres de los componentes UBL utilizados al construir o leer el documento.
        /// </summary>
        private static readonly XNamespace _Cbc = UblXml.Cbc, _Cac = UblXml.Cac;

        /// <summary>
        /// Espacio de nombres del sobre SOAP 1.2.
        /// </summary>
        private static readonly XNamespace _Soap = "http://www.w3.org/2003/05/soap-envelope";

        /// <summary>
        /// Espacio de nombres de la cabecera de mensajería ebMS 3.0.
        /// </summary>
        private static readonly XNamespace _Ebms = "http://docs.oasis-open.org/ebxml-msg/ebms/v3.0/ns/core/200704/";

        /// <summary>
        /// Espacio de nombres del documento de respuesta UBL DocumentStatus.
        /// </summary>
        private static readonly XNamespace _DocumentStatus = "urn:oasis:names:specification:ubl:schema:xsd:DocumentStatus-2";

        #endregion

        #region Métodos Internos Estáticos

        /// <summary>
        /// Interpreta el acuse SOAP/MIME y correlaciona el mensaje y la factura con la petición.
        /// </summary>
        /// <param name="status">Código de estado HTTP recibido.</param>
        /// <param name="contentType">Cabecera Content-Type de la respuesta HTTP.</param>
        /// <param name="bytes">Bytes del documento o respuesta.</param>
        /// <param name="messageId">Identificador del mensaje ebMS esperado; nulo para validación sin ebMS.</param>
        /// <param name="invoiceId">Número de factura que debe identificar el acuse.</param>
        /// <returns>Resultado que conserva el cuerpo original y registra los errores de interpretación en Fault.</returns>
        internal static AeatResponse Parse(int status, string contentType, byte[] bytes, string messageId, string invoiceId)
        {
            var result = new AeatResponse { HttpStatus = status, ContentType = contentType, RawBody = bytes, RequestMessageId = messageId };
            try
            {
                var media = new ContentType(contentType);
                var parts = new Dictionary<string, XElement>(StringComparer.Ordinal);
                XElement envelope;
                XElement documentStatus;
                if (media.MediaType.Equals("multipart/related", StringComparison.OrdinalIgnoreCase))
                {
                    var boundary = media.Boundary;
                    if (string.IsNullOrEmpty(boundary) || boundary.Length > 200)
                        throw new FormatException("Boundary MIME no válido.");
                    var raw = new UTF8Encoding(false, true).GetString(bytes);
                    if (!Regex.IsMatch(raw, @"(?m)^--" + Regex.Escape(boundary) + @"--[ \t]*\r?$"))
                        throw new FormatException("Respuesta MIME incompleta: falta el delimitador final.");
                    var chunks = Regex.Split(raw, @"(?m)^--" + Regex.Escape(boundary) + @"(--)?[ \t]*\r?$" );
                    // Capturas del grupo (--)? no son partes MIME.
                    foreach (var chunk in chunks.Where(c => c.Contains("\r\n\r\n") || c.Contains("\n\n")))
                    {
                        var trimmed = chunk.TrimStart('\r', '\n');
                        var separator = trimmed.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                        var separatorLength = 4;
                        if (separator < 0) { separator = trimmed.IndexOf("\n\n", StringComparison.Ordinal); separatorLength = 2; }
                        var headers = trimmed.Substring(0, separator);
                        headers = Regex.Replace(headers, @"\r?\n[ \t]+", " ");
                        var body = trimmed.Substring(separator + separatorLength).TrimEnd('\r', '\n');
                        var id = Header(headers, "Content-ID").Trim().Trim('<', '>');
                        if (id.Length == 0 || parts.ContainsKey(id))
                            throw new FormatException("Content-ID ausente o duplicado.");
                        var transfer = Header(headers, "Content-Transfer-Encoding").Trim().ToLowerInvariant();
                        if (transfer == "base64") body = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(body));
                        else if (transfer != "" && transfer != "binary" && transfer != "8bit" && transfer != "7bit")
                            throw new FormatException("Codificación MIME no admitida: " + transfer);
                        parts.Add(id, ReadXml(body));
                    }
                    var start = media.Parameters["start"];
                    if (!string.IsNullOrEmpty(start))
                    {
                        if (!parts.TryGetValue(start.Trim('<', '>'), out envelope))
                            throw new FormatException("Parte raíz MIME ausente.");
                    }
                    else envelope = parts.Values.Single(p => p.Name == _Soap + "Envelope");
                    if (SetFault(result, envelope))
                        return result;
                    var reference = envelope.Descendants(_Ebms + "RefToMessageId").SingleOrDefault();
                    if (reference == null || reference.Value != messageId)
                        throw new FormatException("El acuse no corresponde al mensaje enviado.");
                    var payloads = envelope.Descendants(_Ebms + "PayloadInfo").Elements(_Ebms + "PartInfo").ToList();
                    if (payloads.Count != 1)
                        throw new FormatException("Se esperaba un DocumentStatus en el acuse.");
                    var href = (string)payloads[0].Attribute("href");
                    if (href == null || !href.StartsWith("cid:", StringComparison.Ordinal) || !parts.TryGetValue(href.Substring(4), out documentStatus))
                        throw new FormatException("No se encuentra el adjunto del acuse.");
                }
                else if (media.MediaType.Equals("application/soap+xml", StringComparison.OrdinalIgnoreCase))
                {
                    envelope = ReadXml(new UTF8Encoding(false, true).GetString(bytes));
                    if (SetFault(result, envelope))
                        return result;
                    // SendInvoice exige acuse MIME; ValidationInvoice devuelve DocumentStatus en el Body.
                    if (messageId != null)
                        throw new FormatException("Se esperaba una respuesta MIME para el envío.");
                    documentStatus = envelope.Element(_Soap + "Body")?.Elements().SingleOrDefault();
                }
                else throw new FormatException("Tipo de respuesta no admitido: " + media.MediaType);
                if (documentStatus == null || documentStatus.Name != _DocumentStatus + "DocumentStatus")
                    throw new FormatException("No se recibió DocumentStatus.");
                result.ReceiptId = (string)documentStatus.Element(_Cbc + "ID");
                var responses = documentStatus.Elements(_Cac + "DocumentResponse").ToList();
                var summary = responses.Select(r => r.Element(_Cac + "Response")).Where(r => r != null).ToList();
                result.ResponseCode = summary.Count == 1 ? (string)summary[0].Element(_Cbc + "ResponseCode") : null;
                result.Description = string.Join("; ", summary.SelectMany(r => r.Elements(_Cbc + "Description")).Select(x => x.Value));
                foreach (var doc in responses.Elements(_Cac + "DocumentReference")) result.Invoices.Add(new InvoiceResult
                {
                    InvoiceId = (string)doc.Element(_Cbc + "ID"), Code = (string)doc.Element(_Cbc + "DocumentStatusCode"),
                    Description = string.Join("; ", doc.Elements(_Cbc + "DocumentDescription").Select(x => x.Value)),
                    Locator = (string)doc.Element(_Cbc + "ReferencedDocumentInternalAddress")
                });
                // La AEAT puede devolver varios errores DocumentReference para la misma factura.
                if (result.Invoices.Count == 0 || result.Invoices.Any(i => i.InvoiceId != invoiceId))
                    throw new FormatException("El acuse no identifica la factura enviada.");
            }
            catch (Exception ex) when (ex is FormatException || ex is System.Xml.XmlException || ex is InvalidOperationException || ex is ArgumentException)
            { result.Fault = "Respuesta no interpretable: " + ex.Message; }
            return result;
        }

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Comprueba el sobre SOAP 1.2 y extrae el error SOAP cuando existe.
        /// </summary>
        /// <param name="result">Acuse en el que se registra el error SOAP.</param>
        /// <param name="envelope">Elemento raíz del sobre SOAP 1.2.</param>
        /// <returns>true cuando existe un SOAP Fault; false cuando no existe.</returns>
        private static bool SetFault(AeatResponse result, XElement envelope)
        {
            if (envelope.Name != _Soap + "Envelope")
                throw new FormatException("No se recibió un sobre SOAP 1.2.");
            var fault = envelope.Element(_Soap + "Body")?.Element(_Soap + "Fault");
            if (fault == null)
                return false;
            result.Fault = string.Join("; ", fault.Descendants(_Soap + "Value").Concat(fault.Descendants(_Soap + "Text")).Select(x => x.Value));
            return true;
        }

        /// <summary>
        /// Lee una parte XML sin DTD ni resolución de entidades externas.
        /// </summary>
        /// <param name="xml">Contenido XML de entrada.</param>
        /// <returns>Elemento raíz de la parte XML.</returns>
        private static XElement ReadXml(string xml) => XElement.Parse(UblXml.Load(xml.TrimStart('\uFEFF')).OuterXml, LoadOptions.PreserveWhitespace);

        /// <summary>
        /// Obtiene una cabecera MIME y rechaza valores duplicados para el mismo nombre.
        /// </summary>
        /// <param name="headers">Bloque de cabeceras MIME desplegadas.</param>
        /// <param name="name">Nombre del elemento, campo o cabecera que se procesa.</param>
        /// <returns>Valor de la cabecera o cadena vacía si no existe.</returns>
        private static string Header(string headers, string name)
        {
            var matches = Regex.Matches(headers, @"(?im)^" + Regex.Escape(name) + @":[ \t]*(.*?)\r?$");
            if (matches.Count > 1)
                throw new FormatException("Cabecera MIME duplicada: " + name);
            return matches.Count == 0 ? "" : matches[0].Groups[1].Value;
        }

        #endregion

    }
}
