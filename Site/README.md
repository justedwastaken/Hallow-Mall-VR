# Hollow Mall download site

Static one-page download site (`index.html` + `style.css`). No build step - open `index.html` or host the folder anywhere (GitHub Pages, Netlify, Cloudflare Pages, your own server).

## How the APK gets here

The APK is a build artifact and is **not** stored in git. Publish it as a GitHub Release asset:

```powershell
# one-time: install the GitHub CLI (gh) or create the release in the browser
gh release create v0.1.0 "Builds/Quest/HollowMall.apk" --title "Hollow Mall v0.1.0" --notes "First playable build"
```

Then the stable download URL is:

```
https://github.com/<user>/<repo>/releases/latest/download/HollowMall.apk
```

It's already wired into `index.html`.

## Private vs public repo

- **Public repo (recommended for a public site):** the release asset URL above works for anonymous visitors. Done.
- **Private repo:** anonymous visitors cannot download release assets. Either host the APK on your web host and change the link in `index.html`, or keep the site itself behind auth.
- GitHub Pages on a **private** repo requires a paid GitHub plan.

## Hosting on GitHub Pages

1. Make the repo public (or use a separate public repo for the site).
2. Repo Settings -> Pages -> Source: "Deploy from a branch" -> Branch `main`, folder `/Site`.
3. Site URL: `https://<user>.github.io/<repo>/`.
