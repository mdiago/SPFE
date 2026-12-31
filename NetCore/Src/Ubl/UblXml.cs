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
using System.IO;
using System.Text;
using System.Xml;

namespace SPFE.Ubl
{

    /// <summary>
    /// Utilidades de lectura y escritura XML con preservación de espacios y resolución externa deshabilitada.
    /// </summary>
    public static class UblXml
    {
        #region Constantes Públicas Estáticos

        /// <summary>
        /// Espacio de nombres del documento UBL Invoice.
        /// </summary>
        public const string InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";

        /// <summary>
        /// Espacio de nombres de los componentes básicos UBL.
        /// </summary>
        public const string Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

        /// <summary>
        /// Espacio de nombres de los componentes agregados UBL.
        /// </summary>
        public const string Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";

        /// <summary>
        /// Espacio de nombres de las extensiones UBL.
        /// </summary>
        public const string Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";

        #endregion

        #region Métodos Públicos Estáticos

        /// <summary>
        /// Lee XML conservando espacios, prohibiendo DTD y sin resolver recursos externos.
        /// </summary>
        /// <param name="xml">Contenido XML de entrada.</param>
        /// <returns>Documento XML independiente del texto de entrada.</returns>
        public static XmlDocument Load(string xml)
        {
            if (xml == null)
                throw new ArgumentNullException(nameof(xml));
            var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            using (var input = new StringReader(xml))
            using (var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = 16 * 1024 * 1024
            })) doc.Load(reader);
            return doc;
        }

        /// <summary>
        /// Comprueba que el documento contiene una raíz UBL Invoice y no declara DTD.
        /// </summary>
        /// <param name="document">Documento XML que se procesa.</param>
        public static void RequireInvoice(XmlDocument document)
        {
            if (document == null || document.DocumentElement == null ||
                document.DocumentElement.LocalName != "Invoice" ||
                document.DocumentElement.NamespaceURI != InvoiceNamespace)
                throw new ArgumentException("Se requiere un documento UBL Invoice.");
            if (document.DocumentType != null)
                throw new ArgumentException("No se admite DTD.");
        }

        /// <summary>
        /// Serializa el XML como UTF-8 sin BOM, sin añadir sangría ni normalizar saltos de línea.
        /// </summary>
        /// <param name="document">Documento XML que se procesa.</param>
        /// <returns>Bytes del documento XML, incluida su declaración de codificación.</returns>
        public static byte[] ToUtf8(XmlDocument document)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = XmlWriter.Create(stream, new XmlWriterSettings
                { Encoding = new UTF8Encoding(false), Indent = false, NewLineHandling = NewLineHandling.None }))
                    document.Save(writer);
                return stream.ToArray();
            }
        }

        #endregion

    }
}
