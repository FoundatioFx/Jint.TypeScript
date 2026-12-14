<script setup lang="ts">
import { withBase } from 'vitepress'

// The playground is the sample's Monaco app, built for the site by `npm run playground:build` into
// public/playground-app/ together with Jint.TypeScript compiled to WebAssembly. A frame keeps Monaco's styles and
// workers apart from the theme's, and lets the same app run full screen at /playground-app/.
const src = withBase('/playground-app/index.html')
</script>

<template>
  <div class="playground-frame">
    <iframe :src="src" title="Jint.TypeScript playground" allow="clipboard-read; clipboard-write" />
    <noscript>The playground needs JavaScript and WebAssembly.</noscript>
  </div>
</template>
