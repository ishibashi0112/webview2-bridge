import react from "@vitejs/plugin-react";
import { defineConfig, type Plugin } from "vite";

/**
 * 画面に読ませてよいものを、自分のファイルだけにする（Content-Security-Policy）。
 * データに紛れ込んだスクリプトは動かず、外のサーバーにも送れない。
 * ビルドにだけ入れる。開発サーバーは、画面の入れ替えに index.html の中のスクリプトを使うので、入れると動かない
 */
const contentSecurityPolicy: Plugin = {
  name: "content-security-policy",
  apply: "build",
  transformIndexHtml: () => [
    {
      tag: "meta",
      injectTo: "head-prepend",
      attrs: {
        "http-equiv": "Content-Security-Policy",
        content: [
          "default-src 'self'",
          "style-src 'self' 'unsafe-inline'", // 土台のダイアログなどが <style> を足す
          "img-src 'self' data: blob:",
          "font-src 'self' data:",
          "object-src 'none'",
          "base-uri 'none'",
        ].join("; "),
      },
    },
  ],
};

export default defineConfig({
  plugins: [react(), contentSecurityPolicy],
  base: "./", // exe の隣の wwwroot からも、Web サーバーのサブフォルダからも読めるように相対パスで出す
  build: {
    chunkSizeWarningLimit: 1000, // 単位は kB。exe では自分の PC のファイルを読むので、Web サイト向けの既定（500）より緩くする
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: { "/api": "http://localhost:5080" }, // pnpm dev:http のとき Sample.WebHost へ渡す
  },
});
