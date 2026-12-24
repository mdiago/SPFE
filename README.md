# SPFE

Implementación de código abierto para la integración con la **Solución Pública de Facturación Electrónica (SPFE)** de la Agencia Estatal de Administración Tributaria (AEAT).

> [!NOTE]
> Proyecto en fase inicial. Todavía no hay código publicado.

## ¿Qué es la SPFE?

La SPFE es la plataforma pública de facturación electrónica entre empresarios y profesionales, gestionada por la AEAT. Forma parte del sistema español de factura electrónica junto con las plataformas privadas de intercambio, y actúa además como repositorio de facturas.

Las facturas se representan en **UBL**. Las validaciones de la SPFE comprenden las de la norma europea **EN 16931**, las reglas de negocio y las validaciones propias de la plataforma.

## Objetivo

Facilitar a los sistemas de facturación la comunicación con los servicios web de la SPFE: remisión, anulación, consulta y descarga de facturas, y suministro de sus estados.

## Servicios web de la SPFE

| Servicio | Estado en este repositorio |
| --- | --- |
| Remisión de factura electrónica | Pendiente |
| Anulación de factura electrónica | Pendiente |
| Consulta de facturas y estados por identificador | Pendiente |
| Consulta de facturas y estados por filtro | Pendiente |
| Descarga de factura por identificador | Pendiente |
| Descarga de factura por localizador | Pendiente |
| Suministro de estados por el destinatario | Pendiente |
| Suministro de estados por el emisor | Pendiente |
| Validación de factura electrónica (solo en preproducción) | Pendiente |

## Calendario de aplicación

Plazos contados desde la entrada en vigor de la Orden HAC/1028/2026, el 6 de octubre de 2026:

| Fecha | Obligados | Obligación |
| --- | --- | --- |
| 06/10/2027 | Empresarios y profesionales con volumen de operaciones superior a 8 millones de euros | Expedir, remitir y recibir factura electrónica, e informar de los estados de factura y pago |
| 06/10/2028 | Resto de empresarios y profesionales | Expedir, remitir y recibir factura electrónica |
| 06/10/2028 | Personas jurídicas con volumen igual o inferior a 8 millones de euros | Informar de los estados de factura y pago |
| 06/10/2029 | Personas físicas y entidades en régimen de atribución de rentas | Informar de los estados de factura y pago |

Fuente: [nota informativa de la AEAT](https://sede.agenciatributaria.gob.es/Sede/todas-noticias/2026/octubre/7/solucion-publica-facturacion-electronica.html).

## Documentación oficial

- [Página de la SPFE en el portal de desarrolladores de la AEAT](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Solucion_Publica_de_Facturacion_Electronica__SPFE_/Solucion_Publica_de_Facturacion_Electronica__SPFE_.html)
- [Anexo I: factura electrónica y mensajes de estado](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/A1-Proyecto-OM-FE.pdf)
- [Anexo II: mensaje de estados de pago, rechazo, cobro o impago](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/A2-Proyecto-OM-FE.pdf)
- [WSDL de los servicios web](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/wsdl_xsd.zip)
- [Catálogo de servicios web](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/CatalogoServicios.pdf)
- [Formatos de entrada y salida](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/FormatosEntradaSalida.pdf)
- [Ejemplos de peticiones y respuestas](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Solucion_Publica_de_Facturacion_Electronica__SPFE_/SPFE___Descripcion_de_servicios_web/Ejemplos_de_peticiones_y_respuestas_de_servicios_web/Ejemplos_de_peticiones_y_respuestas_de_servicios_web.html)
- [Ejemplo básico de factura UBL](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/factura.xml)
- [Validaciones de la factura electrónica](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/Validaciones_Factura_Electronica.pdf)
- [Reglas de negocio del Anexo I](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/ReglasNegocio_AnexoUno.pdf)
- [Reglas de negocio del Anexo II](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/ReglasNegocio_AnexoDos.pdf)
- [Códigos de error](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Solucion_Publica_de_Facturacion_Electronica__SPFE_/SPFE___Validaciones_y_errores/Listado_de_codigos_de_error/Listado_de_codigos_de_error.html)
- [Portal de pruebas externas](https://preportal.aeat.es)

## Normativa

- Ley 18/2022, de 28 de septiembre, de creación y crecimiento de empresas.
- [Real Decreto 238/2026, de 25 de marzo](https://www.boe.es/buscar/act.php?id=BOE-A-2026-7295), que desarrolla el sistema de facturación electrónica obligatoria entre empresarios y profesionales.
- [Orden HAC/1028/2026, de 2 de octubre](https://www.boe.es/buscar/act.php?id=BOE-A-2026-20587), que regula la SPFE.

## Contribuir

Las sugerencias, dudas y errores se pueden comunicar en [Issues](https://github.com/mdiago/SPFE/issues). También se aceptan *pull requests*.

## Licencia

Distribuido bajo licencia [AGPL-3.0](LICENSE).

## Aviso

Este proyecto es independiente y no está afiliado a la AEAT ni respaldado por ella. En caso de discrepancia prevalecen la normativa y la documentación oficial.
