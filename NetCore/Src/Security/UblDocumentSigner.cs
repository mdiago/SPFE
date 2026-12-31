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
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using System.Xml.Linq;
using SPFE.Ubl;

namespace SPFE.Security
{

    /// <summary>
    /// Firma XMLDSig enveloped RSA-SHA256 de documentos UBL. No implementa XAdES, sellos de tiempo ni validación de confianza PKI.
    /// </summary>
    public static class UblDocumentSigner
    {
        #region Métodos Públicos Estáticos

        /// <summary>
        /// Firma una copia del documento UBL con XMLDSig enveloped RSA-SHA256 y verifica el resultado.
        /// </summary>
        /// <param name="invoice">Documento XML UBL Invoice cuya firma se genera o verifica.</param>
        /// <param name="certificate">Certificado del firmante esperado. Sign requiere acceso a su clave privada; Verify sólo utiliza su parte pública.</param>
        /// <returns>Documento firmado. El documento original permanece intacto.</returns>
        /// <exception cref="InvalidOperationException">Certificado no vigente, sin clave privada o documento ya firmado.</exception>
        /// <exception cref="CryptographicException">No se puede utilizar la clave o verificar la firma generada.</exception>
        public static XmlDocument Sign(XmlDocument invoice, X509Certificate2 certificate)
        {
            UblXml.RequireInvoice(invoice);
            if (certificate == null)
                throw new ArgumentNullException(nameof(certificate));
            if (!certificate.HasPrivateKey || DateTime.Now < certificate.NotBefore || DateTime.Now > certificate.NotAfter)
                throw new InvalidOperationException("Se necesita un certificado vigente con clave privada.");
            var doc = UblXml.Load(invoice.OuterXml);
            if (doc.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl).Count != 0)
                throw new InvalidOperationException("La factura ya contiene una firma.");
            XNamespace ext = UblXml.Ext;
            XNamespace sig = "urn:oasis:names:specification:ubl:schema:xsd:CommonSignatureComponents-2";
            XNamespace sac = "urn:oasis:names:specification:ubl:schema:xsd:SignatureAggregateComponents-2";
            var extension = new XElement(ext + "UBLExtension", new XAttribute(XNamespace.Xmlns + "ext", ext),
                new XElement(ext + "ExtensionURI", "urn:oasis:names:specification:ubl:dsig:enveloped"),
                new XElement(ext + "ExtensionContent", new XElement(sig + "UBLDocumentSignatures", new XAttribute(XNamespace.Xmlns + "sig", sig),
                    new XElement(sac + "SignatureInformation", new XAttribute(XNamespace.Xmlns + "sac", sac)))));
            var extensions = doc.DocumentElement.GetElementsByTagName("UBLExtensions", UblXml.Ext);
            XmlElement container;
            if (extensions.Count == 0)
            {
                container = doc.CreateElement("ext", "UBLExtensions", UblXml.Ext);
                doc.DocumentElement.PrependChild(container);
            }
            else if (extensions.Count == 1 && extensions[0].ParentNode == doc.DocumentElement) container = (XmlElement)extensions[0];
            else throw new ArgumentException("Estructura de extensiones UBL no admitida.");
            var extensionNode = doc.ImportNode(UblXml.Load(extension.ToString(SaveOptions.DisableFormatting)).DocumentElement, true);
            container.AppendChild(extensionNode);
            // Normalizar declaraciones de namespace antes de calcular la firma.
            doc = UblXml.Load(doc.OuterXml);
            var target = doc.GetElementsByTagName("SignatureInformation", sac.NamespaceName);
            if (target.Count != 1)
                throw new ArgumentException("Se requiere un único contenedor de firma.");
            using (var rsa = certificate.GetRSAPrivateKey())
            {
                if (rsa == null)
                    throw new NotSupportedException("Este firmador requiere una clave RSA.");
                var signed = new SignedXml(doc) { SigningKey = rsa };
                signed.SignedInfo.CanonicalizationMethod = SignedXml.XmlDsigExcC14NTransformUrl;
                signed.SignedInfo.SignatureMethod = "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256";
                var reference = new Reference("") { DigestMethod = "http://www.w3.org/2001/04/xmlenc#sha256" };
                reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
                reference.AddTransform(new XmlDsigExcC14NTransform());
                signed.AddReference(reference);
                signed.KeyInfo = new KeyInfo();
                signed.KeyInfo.AddClause(new KeyInfoX509Data(certificate));
                signed.ComputeSignature();
                target[0].AppendChild(doc.ImportNode(signed.GetXml(), true));
            }
            if (!Verify(doc, certificate))
                throw new CryptographicException("No se pudo verificar la firma generada.");
            return doc;
        }

        /// <summary>
        /// Comprueba integridad y correspondencia con el certificado esperado para el perfil de firma generado. No comprueba confianza, revocación ni vigencia PKI.
        /// </summary>
        /// <param name="invoice">Documento XML UBL Invoice cuya firma se genera o verifica.</param>
        /// <param name="certificate">Certificado del firmante esperado. Sign requiere acceso a su clave privada; Verify sólo utiliza su parte pública.</param>
        /// <returns>true si la firma de documento completo es correcta con el certificado indicado; false en caso contrario.</returns>
        public static bool Verify(XmlDocument invoice, X509Certificate2 certificate)
        {
            UblXml.RequireInvoice(invoice);
            if (certificate == null)
                throw new ArgumentNullException(nameof(certificate));
            var signatures = invoice.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl);
            if (signatures.Count != 1)
                return false;
            var signed = new SignedXml(invoice);
            signed.LoadXml((XmlElement)signatures[0]);
            if (signed.SignedInfo.SignatureMethod != "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256" ||
                signed.SignedInfo.CanonicalizationMethod != SignedXml.XmlDsigExcC14NTransformUrl || signed.SignedInfo.References.Count != 1) return false;
            var reference = (Reference)signed.SignedInfo.References[0];
            if (reference.Uri != "" || reference.DigestMethod != "http://www.w3.org/2001/04/xmlenc#sha256" || reference.TransformChain.Count != 2 ||
                reference.TransformChain[0].Algorithm != SignedXml.XmlDsigEnvelopedSignatureTransformUrl ||
                reference.TransformChain[1].Algorithm != SignedXml.XmlDsigExcC14NTransformUrl) return false;
            return signed.CheckSignature(certificate, true);
        }

        #endregion

    }
}
