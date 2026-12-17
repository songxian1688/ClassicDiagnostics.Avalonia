// Avalonia DevTools Jump - VS Code extension (plain JS, no build step)
//
// Multi-window design:
//  - Each VS Code window's extension host listens on a RANDOM free port
//    (port 0), so any number of windows can coexist.
//  - The extension writes a registration file to
//    /tmp/avalonia-jump-instances/<exthost-pid>.json with its port.
//  - DevTools walks its own ancestor PID chain (via /proc/<pid>/status PPid)
//    and finds the registration whose pid is one of its ancestors — that is
//    the window that launched the debugged app (F5). Matching falls back to
//    "most recent debug session" for non-F5 launches.
//  - The extension replies with an ACK ("ok" line) so DevTools can confirm
//    delivery and report failures.
//
// Message format (newline-delimited JSON):
//   {"path":"/abs/file.axaml","line":26,"col":12}
// Reply: "ok\n"

const net = require('net');
const fs = require('fs');
const os = require('os');
const path = require('path');
const vscode = require('vscode');

const REG_DIR = path.join(os.tmpdir(), 'avalonia-jump-instances');
const REG_FILE = path.join(REG_DIR, `${process.pid}.json`);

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

function registerInstance(port) {
    try {
        fs.mkdirSync(REG_DIR, { recursive: true });
        fs.writeFileSync(REG_FILE, JSON.stringify({
            pid: process.pid,
            port: port,
            workspace: vscode.workspace.workspaceFolders?.[0]?.uri.fsPath ?? null,
            updatedAt: Date.now()
        }));
    } catch (e) {
        // Best effort only.
    }
}

function unregisterInstance() {
    try { fs.rmSync(REG_FILE, { force: true }); } catch (e) { }
}

function startServer(context) {
    stopServer();

    server = net.createServer((socket) => {
        // Only loopback connections are possible (server binds to 127.0.0.1).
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
                    socket.write('ok\n');
                } catch (e) {
                    // Ignore malformed messages.
                }
            }
        });
        socket.on('error', () => { });
    });

    server.on('error', (err) => {
        if (statusItem) {
            statusItem.text = '$(debug-disconnect) Avalonia Jump: ' + err.message;
        }
        server = null;
    });

    // Port 0 = let the OS pick a free port; every window gets its own.
    server.listen(0, '127.0.0.1', () => {
        const port = server.address().port;
        registerInstance(port);
        if (statusItem) {
            statusItem.text = '$(radio-tower) Avalonia Jump :' + port;
            statusItem.tooltip = 'Listening on 127.0.0.1:' + port +
                ' (registered as PID ' + process.pid + ', reachable via ' + REG_DIR + ')';
        }
    });

    context.subscriptions.push({ dispose: stopServer });
}

function stopServer() {
    unregisterInstance();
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

    // Track debug sessions so DevTools can fall back to the window that
    // most recently started debugging when the PID chain doesn't match.
    try {
        context.subscriptions.push(
            vscode.debug.onDidStartDebugSession((session) => {
                try {
                    const entry = JSON.parse(fs.readFileSync(REG_FILE, 'utf8'));
                    entry.lastDebugStart = Date.now();
                    fs.writeFileSync(REG_FILE, JSON.stringify(entry));
                } catch (e) { }
            })
        );
    } catch (e) { }

    context.subscriptions.push(
        vscode.commands.registerCommand('avaloniaDevToolsJump.restartServer', () => startServer(context))
    );

    startServer(context);
}

function deactivate() {
    stopServer();
}

module.exports = { activate, deactivate };