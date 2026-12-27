import { dotnet } from './_framework/dotnet.js';

// The player can choose any language, not only the one of the browser.
const runtime = await dotnet.withConfig({ loadAllSatelliteResources: true }).create();
await runtime.runMain(runtime.getConfig().mainAssemblyName, []);
