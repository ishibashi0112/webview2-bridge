import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

export default defineConfig({
  plugins: [react()],
  base: "./", // exe の隣の wwwroot からも、Web サーバーのサブフォルダからも読めるように相対パスで出す
  server: {
    port: 5173,
    strictPort: true,
    proxy: { "/api": "http://localhost:5080" }, // pnpm dev:http のとき Sample.WebHost へ渡す
  },
});
