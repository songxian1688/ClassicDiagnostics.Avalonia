// Avalonia DevTools Jump - VS Code extension (plain JS, no build step)
// Listens on 127.0.0.1:<port> for newline-delimited JSON messages:
//   {"path":"/abs/file.axaml","line":26,"col":12}
// and opens the file at that position in the current VS Code window.

const net = require('net');
const vscode = require('vscode');

let server = null;
let statusItem = null;

function openLocation(msg) {
    let filePath = msg.path;
    let line = typeof msg.line === 'number' ? msg.line : 1;
    let col = typeof msg.col === 'number' ? msg.col : 1;

    if (!filePath || typeof filePath !== 'string') {
        return;
    }

    // Accept file:// URIs as well as plain paths.
    if (filePath.startsWith('file://')) {
        filePath = decodeURIComponent(filePath.substring('file://'.length));
    }

    // Clamp to sane values (protocol is 1-based).
    line = Math.max(1, Math.floor(line));
    col = Math.max(1, Math.floor(col));

    const uri = vscode.Uri.file(filePath);
    const pos = new vscode.Position(line - 1, col - 1);

    vscode.window.showTextDocument(uri, {
        selection: new vscode.Range(pos, pos),
        preview: false,
        preserveFocus: false
    }).then(() => {
        // Reveal the line centered in the editor.
        const editor = vscode.window.activeTextEditor;
        if (editor) {
            editor.revealRange(new vscode.Range(pos, pos),
                vscode.TextEditorRevealType.InCenterIfOutsideViewport);
        }
    }, (err) => {
        vscode.window.showWarningMessage('Avalonia DevTools Jump: cannot open ' + filePath + ' (' + err.message + ')');
    });
}

function startServer(context) {
    stopServer();

    const port = vscode.workspace.getConfiguration('avaloniaDevToolsJump').get('port', 17890);

    server = net.createServer((socket) => {
        // Only loopback connections are accepted (server binds to 127.0.0.1).
        let buffer = '';
        socket.setEncoding('utf8');
        socket.on('data', (chunk) => {
            buffer += chunk;
            // Guard against unbounded input from a misbehaving client.
            if (buffer.length > 64 * 1024) {
                buffer = '';
                return;
            }
            let idx;
            while ((idx = buffer.indexOf('\n')) >= 0) {
                const lineStr = buffer.substring(0, idx).trim();
                buffer = buffer.substring(idx + 1);
                if (!lineStr) { continue; }
                try {
                    openLocation(JSON.parse(lineStr));
                } catch (e) {
                    // Ignore malformed messages.
                }
            }
        });
        socket.on('error', () => { });
    });

    server.on('error', (err) => {
        if (statusItem) {
            statusItem.text = '$(debug-disconnect) Avalonia Jump: port ' + port + ' in use';
            statusItem.tooltip = 'Another VS Code window may own the port. ' + err.message;
        }
        server = null;
    });

    server.listen(port, '127.0.0.1', () => {
        if (statusItem) {
            statusItem.text = '$(radio-tower) Avalonia Jump :' + port;
            statusItem.tooltip = 'Listening on 127.0.0.1:' + port + ' for DevTools source locations';
        }
    });

    context.subscriptions.push({ dispose: stopServer });
}

function stopServer() {
    if (server) {
        try { server.close(); } catch (e) { }
        server = null;
    }
}

function activate(context) {
    statusItem = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Right, 100);
    statusItem.command = 'avaloniaDevToolsJump.restartServer';
    statusItem.show();
    context.subscriptions.push(statusItem);

    context.subscriptions.push(
        vscode.commands.registerCommand('avaloniaDevToolsJump.restartServer', () => startServer(context))
    );

    startServer(context);
}

function deactivate() {
    stopServer();
}

module.exports = { activate, deactivate };