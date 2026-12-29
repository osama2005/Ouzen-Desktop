//! GitHub Releases SemVer comparator, release JSON parser, and SHA256SUMS lookup.

use crate::json::{self, Json};

#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord)]
pub struct SemVer {
    pub major: u32,
    pub minor: u32,
    pub patch: u32,
}

impl SemVer {
    pub fn parse(raw: &str) -> Option<Self> {
        let s = raw.trim().trim_start_matches(['v', 'V']);
        let main = s.split(['-', '+']).next()?;
        let mut parts = main.split('.');
        let major = parts.next()?.parse::<u32>().ok()?;
        let minor = parts.next().unwrap_or("0").parse::<u32>().ok()?;
        let patch = parts.next().unwrap_or("0").parse::<u32>().ok()?;
        Some(Self { major, minor, patch })
    }

    pub fn format(self) -> String {
        format!("{}.{}.{}", self.major, self.minor, self.patch)
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct UpdateInfo {
    pub current_version: String,
    pub latest_version: String,
    pub update_available: bool,
    pub release_name: String,
    pub release_notes: String,
    pub html_url: String,
    pub published_at: String,
    pub setup_filename: String,
    pub setup_download_url: String,
    pub setup_size: u64,
    pub checksums_url: String,
}

impl UpdateInfo {
    pub fn to_json(&self) -> Json {
        let mut obj = Json::object();
        obj.set("currentVersion", Json::String(self.current_version.clone()));
        obj.set("latestVersion", Json::String(self.latest_version.clone()));
        obj.set("updateAvailable", Json::Bool(self.update_available));
        obj.set("releaseName", Json::String(self.release_name.clone()));
        obj.set("releaseNotes", Json::String(self.release_notes.clone()));
        obj.set("htmlUrl", Json::String(self.html_url.clone()));
        obj.set("publishedAt", Json::String(self.published_at.clone()));
        obj.set("setupFilename", Json::String(self.setup_filename.clone()));
        obj.set("setupDownloadUrl", Json::String(self.setup_download_url.clone()));
        obj.set("setupSize", Json::Number(self.setup_size as f64));
        obj.set("checksumsUrl", Json::String(self.checksums_url.clone()));
        obj
    }
}

pub fn parse_github_release_json(current_ver: &str, body: &str) -> Result<UpdateInfo, String> {
    let cur = SemVer::parse(current_ver).ok_or_else(|| "Invalid current version".to_string())?;
    let val = json::parse(body).map_err(|e| format!("Invalid release JSON: {e}"))?;

    if val.get_bool("draft").unwrap_or(false) || val.get_bool("prerelease").unwrap_or(false) {
        return Ok(UpdateInfo {
            current_version: cur.format(),
            latest_version: cur.format(),
            update_available: false,
            release_name: String::new(),
            release_notes: String::new(),
            html_url: String::new(),
            published_at: String::new(),
            setup_filename: String::new(),
            setup_download_url: String::new(),
            setup_size: 0,
            checksums_url: String::new(),
        });
    }

    let tag = val.get_str("tag_name").ok_or("Missing tag_name in release JSON")?;
    let latest = SemVer::parse(tag).ok_or_else(|| format!("Invalid release tag: {tag}"))?;
    let mut setup_filename = String::new();
    let mut setup_download_url = String::new();
    let mut setup_size = 0u64;
    let mut checksums_url = String::new();

    if let Some(assets) = val.get("assets").and_then(Json::as_array) {
        for a in assets {
            let name = a.get_str("name").unwrap_or("");
            let url = a.get_str("browser_download_url").unwrap_or("");
            if name.eq_ignore_ascii_case("SHA256SUMS.txt") {
                checksums_url = url.to_string();
            } else if name.to_ascii_lowercase().ends_with("setup.exe") && setup_download_url.is_empty() {
                setup_filename = name.to_string();
                setup_download_url = url.to_string();
                setup_size = a.get_i64("size").unwrap_or(0).max(0) as u64;
            }
        }
    }

    Ok(UpdateInfo {
        current_version: cur.format(),
        latest_version: latest.format(),
        update_available: latest > cur,
        release_name: val.get_str("name").unwrap_or(tag).to_string(),
        release_notes: val.get_str("body").unwrap_or("").to_string(),
        html_url: val.get_str("html_url").unwrap_or("").to_string(),
        published_at: val.get_str("published_at").unwrap_or("").to_string(),
        setup_filename,
        setup_download_url,
        setup_size,
        checksums_url,
    })
}

pub fn parse_sha256sums(text: &str, filename: &str) -> Option<String> {
    let target = filename.trim();
    for line in text.lines() {
        let mut parts = line.split_whitespace();
        let hash = parts.next()?;
        let name = parts.next().unwrap_or("").trim_start_matches('*');
        if hash.len() == 64
            && hash.bytes().all(|b| b.is_ascii_hexdigit())
            && name.eq_ignore_ascii_case(target)
        {
            return Some(hash.to_ascii_uppercase());
        }
    }
    None
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn semver_ordering_and_release_parsing() {
        assert!(SemVer::parse("v4.1.0") > SemVer::parse("4.0.0"));
        assert_eq!(SemVer::parse("V4.0.0-beta.1"), SemVer::parse("4.0.0"));
        assert!(SemVer::parse("invalid").is_none());

        let sample = r#"{
            "tag_name": "v4.1.0",
            "name": "Ouzen Desktop v4.1.0",
            "body": "Bug fixes and faster UI.",
            "html_url": "https://github.com/osama2005/Ouzen-Desktop/releases/tag/v4.1.0",
            "published_at": "2027-01-01T12:00:00Z",
            "draft": false,
            "prerelease": false,
            "assets": [
                {"name": "OuzenDesktop-4.1.0-x64-Setup.exe", "size": 12345678, "browser_download_url": "https://example.com/setup.exe"},
                {"name": "SHA256SUMS.txt", "size": 250, "browser_download_url": "https://example.com/SHA256SUMS.txt"}
            ]
        }"#;
        let info = parse_github_release_json("4.0.0", sample).unwrap();
        assert!(info.update_available);
        assert_eq!(info.latest_version, "4.1.0");
        assert_eq!(info.setup_filename, "OuzenDesktop-4.1.0-x64-Setup.exe");
        assert_eq!(info.setup_size, 12345678);
        assert_eq!(info.checksums_url, "https://example.com/SHA256SUMS.txt");

        let same = parse_github_release_json("4.1.0", sample).unwrap();
        assert!(!same.update_available);
        let newer = parse_github_release_json("5.0.0", sample).unwrap();
        assert!(!newer.update_available);

        assert!(SemVer::parse("4.1.0") > SemVer::parse("4.0.0"));
        let sample_420 = sample.replace("4.1.0", "4.2.0");
        let up_420 = parse_github_release_json("4.1.0", &sample_420).unwrap();
        assert!(up_420.update_available);
        assert_eq!(up_420.latest_version, "4.2.0");
    }

    #[test]
    fn parses_sha256sums_lines() {
        let hash = "61D23762E54048636E376D0804900184315B9DC2A266EBF273482CEBBBC4405D";
        let text = format!("{hash}  OuzenDesktop-4.1.0-x64-Setup.exe\n");
        assert_eq!(
            parse_sha256sums(&text, "OuzenDesktop-4.1.0-x64-Setup.exe"),
            Some(hash.to_string())
        );
        assert!(parse_sha256sums(&text, "Other.exe").is_none());
    }
}
