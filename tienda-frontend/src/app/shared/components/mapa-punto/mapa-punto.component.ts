import {
  AfterViewInit, Component, ElementRef, EventEmitter, Input,
  NgZone, OnChanges, OnDestroy, Output, SimpleChanges, ViewChild
} from '@angular/core';
import * as L from 'leaflet';

/**
 * Un mapa con un pin que se puede mover.
 *
 * Existe porque ninguna de las dos formas de dar la ubicación da en el punto
 * exacto por sí sola: el GPS del navegador se equivoca por decenas o cientos
 * de metros según el aparato, y el enlace de Google Maps obliga a salir de la
 * página, compartir y volver. Con el mapa, el cliente ve dónde quedó y
 * arrastra el pin a su puerta.
 *
 * Usa OpenStreetMap y no Google: no lleva llave ni cobra por carga de mapa,
 * que en una tienda de pueblo es la diferencia entre tenerlo y no tenerlo.
 *
 * El marcador es un `divIcon` dibujado con CSS en vez de las imágenes que trae
 * Leaflet. Esas imágenes se rompen al compilar en Angular, porque el CSS las
 * busca en una ruta que el empaquetado cambia, y el pin sale invisible.
 */
@Component({
  selector: 'app-mapa-punto',
  templateUrl: './mapa-punto.component.html',
  styleUrls: ['./mapa-punto.component.scss']
})
export class MapaPuntoComponent implements AfterViewInit, OnChanges, OnDestroy {

  @Input() lat: number | null = null;
  @Input() lng: number | null = null;

  /** Alto del mapa en píxeles. */
  @Input() alto = 260;

  @Input() zoom = 17;

  /** Texto de ayuda arriba del mapa. Vacío para no mostrar ninguno. */
  @Input() ayuda = 'Arrastra el pin hasta tu puerta, o toca el punto exacto.';

  /** Cada vez que el pin se mueve. */
  @Output() movido = new EventEmitter<{ lat: number; lng: number }>();

  @ViewChild('lienzo') lienzo!: ElementRef<HTMLDivElement>;

  private mapa: L.Map | null = null;
  private pin: L.Marker | null = null;

  /**
   * Lo último que este componente emitió.
   *
   * Sirve para no reaccionar al eco: el padre guarda lo que le llega y lo
   * devuelve por el @Input, y sin esto el mapa se recentraría en cada arrastre
   * y el pin se sentiría pegajoso.
   */
  private propio: { lat: number; lng: number } | null = null;

  constructor(private zona: NgZone) { }

  ngAfterViewInit(): void {
    // Leaflet mueve el DOM en cada gesto del mouse. Fuera de la zona de
    // Angular para no disparar una detección de cambios por cada píxel.
    this.zona.runOutsideAngular(() => this.crear());
  }

  ngOnChanges(cambios: SimpleChanges): void {
    if (!this.mapa || !this.pin) return;
    if (!cambios['lat'] && !cambios['lng']) return;
    if (this.lat == null || this.lng == null) return;

    if (this.propio && this.propio.lat === this.lat && this.propio.lng === this.lng) {
      return;
    }

    const punto = L.latLng(this.lat, this.lng);
    this.pin.setLatLng(punto);
    this.mapa.setView(punto, Math.max(this.mapa.getZoom(), this.zoom));
  }

  ngOnDestroy(): void {
    this.mapa?.remove();
    this.mapa = null;
  }

  private crear(): void {
    const inicio = L.latLng(this.lat ?? 0, this.lng ?? 0);

    this.mapa = L.map(this.lienzo.nativeElement, {
      center: inicio,
      zoom: this.zoom,
      // En el celular el mapa ocupa el ancho de la pantalla, y el dedo que
      // quiere bajar por el formulario se queda atrapado haciendo zoom
      scrollWheelZoom: false
    });

    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; colaboradores de '
        + '<a href="https://www.openstreetmap.org/copyright" target="_blank" '
        + 'rel="noopener">OpenStreetMap</a>'
    }).addTo(this.mapa);

    this.pin = L.marker(inicio, {
      draggable: true,
      autoPan: true,
      icon: L.divIcon({
        className: 'pin-casa',
        html: '<span class="pin-casa__punta"></span>',
        iconSize: [26, 34],
        iconAnchor: [13, 34]
      })
    }).addTo(this.mapa);

    this.pin.on('dragend', () => this.avisar(this.pin!.getLatLng()));

    // Tocar el mapa también mueve el pin: arrastrar con el dedo en una
    // pantalla chica es incómodo, y un toque es un solo gesto.
    this.mapa.on('click', (e: L.LeafletMouseEvent) => {
      this.pin!.setLatLng(e.latlng);
      this.avisar(e.latlng);
    });

    // El mapa nace dentro de un formulario que acaba de aparecer. Si se dibuja
    // antes de que el navegador le dé su tamaño, salen las fotos a medias.
    setTimeout(() => this.mapa?.invalidateSize(), 0);
  }

  private avisar(punto: L.LatLng): void {
    // Seis decimales son ~11 cm: más que suficiente, y evita mandar el
    // chorro de decimales que da el arrastre.
    const lat = Number(punto.lat.toFixed(6));
    const lng = Number(punto.lng.toFixed(6));

    this.propio = { lat, lng };

    // De vuelta a la zona de Angular: el padre tiene que enterarse.
    this.zona.run(() => this.movido.emit({ lat, lng }));
  }
}
