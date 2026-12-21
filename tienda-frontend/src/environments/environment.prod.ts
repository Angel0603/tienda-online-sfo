/**
 * Configuración de producción.
 *
 * Angular reemplaza environment.ts por este archivo al compilar con
 * --configuration production, gracias al "fileReplacements" de angular.json.
 *
 * Las rutas son relativas al dominio: /api y /hubs los atiende Caddy y los
 * reenvía al backend. Así no hay que escribir aquí el dominio, el mismo
 * compilado sirve en cualquier dominio, y el navegador no cruza origen —
 * no hay CORS que configurar ni cookies que se pierdan.
 */
export const environment = {
  production: true,
  apiUrl: '/api',
  signalrUrl: '/hubs',
  whatsappNumero: '527712996947',
  vendedorId: '713038d1-8d82-4d08-a692-16c1a86bcc1d',
  cloudinary: {
    cloudName: 'cgxm5ypu',
    uploadPreset: 'img-local-preset'
  }
};
