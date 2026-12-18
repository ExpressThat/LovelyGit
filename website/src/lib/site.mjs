export const origin = "https://www.lovelygit.com";
export const signals = Object.freeze({ enabled:true, search:"yes", aiInput:"yes", aiTrain:"yes" });

// Worker-rendered pages bypass Cloudflare's static _headers file.
export const signalValue = `ai-train=${signals.aiTrain}, search=${signals.search}, ai-input=${signals.aiInput}`;
