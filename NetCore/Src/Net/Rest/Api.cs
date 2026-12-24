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
    serving SPFE services on the fly in a web application, 
    shipping SPFE with a closed source product.
    
    For more information, please contact Irene Solutions SL. at this
    address: info@irenesolutions.com
 */

namespace SPFE.Net.Rest
{

    /// <summary>
    /// Configuración del API REST de SPFE en el backend Kivu.
    /// Los endpoints deben ser facilitados por el integrador.
    /// </summary>
    public class Api
    {

        #region Propiedades Públicas de Instancia

        /// <summary>
        /// Clave de acceso al servicio.
        /// </summary>
        public string ServiceKey { get; set; }

        /// <summary>
        /// Endpoint de creación de facturas.
        /// </summary>
        public string EndPointCreate { get; set; }

        /// <summary>
        /// Endpoint de anulación de facturas.
        /// </summary>
        public string EndPointCancel { get; set; }

        /// <summary>
        /// Endpoint de consulta de facturas por identificador.
        /// </summary>
        public string EndPointGetInvoices { get; set; }

        /// <summary>
        /// Endpoint de consulta de facturas por filtro.
        /// </summary>
        public string EndPointGetFilteredList { get; set; }

        /// <summary>
        /// Endpoint de descarga de facturas por identificador.
        /// </summary>
        public string EndPointDownloadByID { get; set; }

        /// <summary>
        /// Endpoint de descarga de facturas por localizador.
        /// </summary>
        public string EndPointDownloadByLOC { get; set; }

        /// <summary>
        /// Endpoint de comunicación de estados del destinatario.
        /// </summary>
        public string EndPointCustomerEvents { get; set; }

        /// <summary>
        /// Endpoint de comunicación de estados del emisor.
        /// </summary>
        public string EndPointSupplierEvents { get; set; }

        /// <summary>
        /// Endpoint de validación de facturas.
        /// </summary>
        public string EndPointValidate { get; set; }

        #endregion

    }

}
