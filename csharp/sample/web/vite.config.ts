import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

export default defineConfig({
  plugins: [react()],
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
