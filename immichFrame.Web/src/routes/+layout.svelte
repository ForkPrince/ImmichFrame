<script lang="ts">
	import '../app.css';
	import { base } from '$app/paths';
	import { onMount } from 'svelte';
	import { useViewportHeight } from '$lib/hooks/useViewportHeight';

	interface Props {
		children?: import('svelte').Snippet;
	}

	let { children }: Props = $props();

	onMount(() => {
		useViewportHeight();
	});
</script>

<link rel="stylesheet" href="{base}/static/custom.css" />

{@render children?.()}
