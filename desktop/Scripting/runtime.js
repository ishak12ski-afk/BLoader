'use strict';

const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path').posix;

async function main() {
    const { entry, modules } = JSON.parse(fs.readFileSync(0, 'utf8'));
    const context = vm.createContext(Object.create(null), {
        codeGeneration: { strings: false, wasm: false }
    });
    vm.runInContext(`
        globalThis.messages = [];
        globalThis.gameSettings = {};
        globalThis.blpc = Object.freeze({
            showFrameRate(value) {
                if (typeof value !== "boolean") throw new TypeError("showFrameRate expects a boolean");
                gameSettings.showFrameRate = value;
            },
            setMinimumZoom(value) {
                if (typeof value !== "number" || !Number.isFinite(value) || value < 0.5 || value > 2)
                    throw new RangeError("setMinimumZoom expects a number from 0.5 to 2");
                gameSettings.minimumZoom = value;
            }
        });
        function record(...args) {
            if (messages.length < 100)
                messages.push(args.slice(0, 10).map(value => String(value).slice(0, 300)).join(" "));
        }
        globalThis.console = Object.freeze({ log: record, warn: record, error: record });
        globalThis.Mod = class Mod {};
    `, context);

    const graph = new Map();
    function resolve(specifier, parent) {
        if (!specifier.startsWith('./') && !specifier.startsWith('../'))
            throw new Error('Only relative imports inside the .bmod are supported: ' + specifier);
        const name = path.normalize(path.join(path.dirname(parent), specifier));
        if (!Object.hasOwn(modules, name))
            throw new Error('Missing package module: ' + name);
        return name;
    }

    function getModule(name) {
        if (!graph.has(name))
            graph.set(name, new vm.SourceTextModule(modules[name], { context, identifier: name }));
        return graph.get(name);
    }

    async function evaluate(name) {
        const module = getModule(name);
        if (module.status === 'unlinked')
            await module.link((specifier, parent) => getModule(resolve(specifier, parent.identifier)));
        if (module.status === 'linked')
            await module.evaluate({ timeout: 1500 });
        if (module.status === 'errored')
            throw module.error;
        return module;
    }

    const root = await evaluate(entry);
    for (const name of Object.keys(modules).sort()) {
        if (name.startsWith('Common/') || name.startsWith('Content/'))
            await evaluate(name);
    }
    context.blpcEntry = root.namespace.default;
    await vm.runInContext(`
        (async function () {
            if (typeof blpcEntry !== 'function' || !(blpcEntry.prototype instanceof Mod))
                throw new Error('The default export must extend Mod.');
            const mod = new blpcEntry();
            if (typeof mod.Load === 'function')
                await mod.Load();
        })()
    `, context, { timeout: 1500 });
    process.stdout.write(vm.runInContext(
        'JSON.stringify({ Log: messages.join("\\n"), Settings: gameSettings })',
        context, { timeout: 1500 }));
}

const watchdog = setTimeout(() => {
    process.stderr.write('JS Load() did not finish within 4 seconds.');
    process.exit(1);
}, 4000);

main().catch(error => {
    process.stderr.write(String(error.stack || error));
    process.exitCode = 1;
}).finally(() => clearTimeout(watchdog));
