function handler(event) {
    var request = event.request;
    var hostHeader = request.headers.host && request.headers.host.value;

    if (hostHeader && hostHeader.startsWith('www.')) {
        var apexHost = hostHeader.slice(4);
        var qs = Object.keys(request.querystring || {})
            .map(function (k) {
                var entry = request.querystring[k];
                return entry.value ? k + '=' + entry.value : k;
            })
            .join('&');
        var location = 'https://' + apexHost + request.uri + (qs ? '?' + qs : '');

        return {
            statusCode: 301,
            statusDescription: 'Moved Permanently',
            headers: {
                location: { value: location }
            }
        };
    }

    var uri = request.uri;
    if (uri !== '/' && !uri.includes('.')) {
        request.uri = '/index.html';
    }

    return request;
}
