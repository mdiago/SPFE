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
using System.Security.Cryptography.X509Certificates;

namespace SPFE.Security
{

    /// <summary>
    /// Acceso de sólo lectura a certificados concretos del almacén personal de Windows, sin exportar claves privadas.
    /// </summary>
    public static class CertificateStore
    {
        #region Métodos Públicos Estáticos

        /// <summary>
        /// Obtiene un certificado único y vigente por su huella, con clave privada asociada.
        /// </summary>
        /// <param name="thumbprint">Huella del certificado que se desea seleccionar.</param>
        /// <param name="location">Almacén personal CurrentUser o LocalMachine que se consultará.</param>
        /// <returns>Certificado que el llamante debe liberar mediante Dispose.</returns>
        public static X509Certificate2 Find(string thumbprint, StoreLocation location)
        {
            if (string.IsNullOrWhiteSpace(thumbprint))
                throw new ArgumentException("Indique la huella del certificado.");
            using (var store = new X509Store(StoreName.My, location))
            {
                store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint.Replace(" ", ""), false);
                if (matches.Count != 1)
                    throw new InvalidOperationException("No se encontró un certificado único en " + location);
                var certificate = matches[0];
                if (!certificate.HasPrivateKey || DateTime.Now < certificate.NotBefore || DateTime.Now > certificate.NotAfter)
                { certificate.Dispose(); throw new InvalidOperationException("El certificado no está vigente o no tiene clave privada."); }
                return certificate;
            }
        }

        #endregion

    }
}
