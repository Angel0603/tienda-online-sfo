import { Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { BehaviorSubject } from 'rxjs';
import { Pedido } from '../models/pedido.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class SignalrService {
  private hubConnection?: signalR.HubConnection;
  private _nuevoPedido = new BehaviorSubject<Pedido | null>(null);

  nuevoPedido$ = this._nuevoPedido.asObservable();

  conectar(vendedorId: string): void {
    this.hubConnection = new signalR.HubConnectionBuilder()
      .withUrl(environment.signalrUrl + '/pedidos')
      .withAutomaticReconnect()
      .build();

    this.hubConnection.start()
      .then(() => {
        this.hubConnection!.invoke('UnirseAGrupoVendedor', vendedorId);
      })
      .catch(err => console.error('Error conectando SignalR:', err));

    this.hubConnection.on('NuevoPedido', (pedido: Pedido) => {
      this._nuevoPedido.next(pedido);
    });
  }

  desconectar(): void {
    this.hubConnection?.stop();
  }
}