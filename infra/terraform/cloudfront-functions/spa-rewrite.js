function handler(event) {
    var request = event.request;
    var uri = request.uri;

    // Si la ruta apunta a un archivo con extensión (ej. .js, .css, .png, .svg, .ico, .json)
    // o a la raíz explícita, no reescribir.
    if (uri === '/' || uri.includes('.')) {
        return request;
    }

    // Rutas profundas del SPA React Router -> /index.html
    // Las rutas /api/*, /health, /openapi/*, /swagger* y /assets/* tienen sus propios
    // cache behaviors con mayor precedencia en CloudFront y nunca pasan por esta función.
    request.uri = '/index.html';
    return request;
}
