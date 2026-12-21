import { Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { BehaviorSubject, Subject } from 'rxjs';
import { Pedido } from '../models/pedido.model';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class SignalrService {
  private hubConnection?: signalR.HubConnection;

  /**
   * Subject y no BehaviorSubject: un BehaviorSubject le entrega al que se
   * suscribe el último pedido recibido, y la pantalla lo trataría como nuevo
   * cada vez que se entra a la lista.
   */
  private _nuevoPedido = new Subject<Pedido>();
  nuevoPedido$ = this._nuevoPedido.asObservable();

  /**
   * Un pedido que cambió: hoy, porque el cliente corrigió su entrega desde la
   * consulta pública. Va aparte de nuevoPedido$ porque la pantalla hace cosas
   * distintas — uno se agrega arriba, el otro reemplaza al que ya estaba.
   */
  private _pedidoActualizado = new Subject<Pedido>();
  pedidoActualizado$ = this._pedidoActualizado.asObservable();

  /** Para poder mostrar "en vivo" o "sin conexión" en la pantalla. */
  private _conectado = new BehaviorSubject<boolean>(false);
  conectado$ = this._conectado.asObservable();

  constructor(private auth: AuthService) { }

  conectar(): void {
    // Una sola conexión por sesión: entrar y salir de la lista de pedidos no
    // debe abrir una nueva cada vez
    if (this.hubConnection &&
        this.hubConnection.state !== signalR.HubConnectionState.Disconnected) {
      return;
    }

    this.hubConnection = new signalR.HubConnectionBuilder()
      .withUrl(environment.signalrUrl + '/pedidos', {
        // Esto es lo que faltaba y causaba el 401. El hub exige autenticación,
        // y un WebSocket no manda encabezados: el token tiene que ir en la
        // query, que es de donde lo lee el backend en OnMessageReceived.
        accessTokenFactory: () => this.auth.getToken() ?? ''
      })
      // Por omisión SignalR registra en nivel Information, y ahí imprime en la
      // consola la URL completa del hub — con el token dentro. Cualquiera que
      // abra la consola en la máquina del vendedor lo ve y lo copia. En
      // desarrollo se dejan los avisos, que sirven para detectar
      // reconexiones; en producción solo los errores.
      .configureLogging(
        environment.production ? signalR.LogLevel.Error : signalR.LogLevel.Warning
      )
      .withAutomaticReconnect()
      .build();

    this.hubConnection.on('NuevoPedido', (pedido: Pedido) => {
      this._nuevoPedido.next(pedido);
    });

    this.hubConnection.on('PedidoActualizado', (pedido: Pedido) => {
      this._pedidoActualizado.next(pedido);
    });

    this.hubConnection.onreconnected(() => this._conectado.next(true));
    this.hubConnection.onreconnecting(() => this._conectado.next(false));
    this.hubConnection.onclose(() => this._conectado.next(false));

    this.hubConnection.start()
      .then(() => this._conectado.next(true))
      .catch(err => {
        this._conectado.next(false);
        // Solo el mensaje: el objeto de error de SignalR trae la URL del hub,
        // y con ella el token, de vuelta a la consola.
        console.error('No se pudo conectar a SignalR:', err?.message ?? err);
      });

    // No se invoca UnirseAGrupoVendedor: el hub mete la conexión a su grupo en
    // OnConnectedAsync, usando el id del token. Hacerlo desde aquí sería pedir
    // algo que el servidor ya hizo, y después de una reconexión habría que
    // acordarse de repetirlo.
  }

  desconectar(): void {
    this.hubConnection?.stop();
    this.hubConnection = undefined;
    this._conectado.next(false);
  }
}
