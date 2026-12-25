use std::ffi::CStr;
use std::os::raw::c_char;

const TRACKER_DOMAINS: &[&str] = &[
    "doubleclick.net",
    "google-analytics.com",
    "googletagmanager.com",
    "connect.facebook.net",
    "facebook.net",
    "pixel.facebook.com",
    "analytics.twitter.com",
    "ads-twitter.com",
    "static.ads-twitter.com",
    "scorecardresearch.com",
    "quantserve.com",
    "hotjar.com",
    "segment.io",
    "api.segment.io",
    "amplitude.com",
    "cdn.amplitude.com",
    "mixpanel.com",
    "api.mixpanel.com",
    "clarity.ms",
    "bat.bing.com",
    "adnxs.com",
    "adsrvr.org",
    "taboola.com",
    "outbrain.com",
    "criteo.com",
    "branch.io",
];

fn is_tracker_host(host: &str) -> bool {
    let normalized = host.trim_end_matches('.').to_ascii_lowercase();
    TRACKER_DOMAINS.iter().any(|domain| {
        normalized == *domain
            || normalized
                .strip_suffix(domain)
                .is_some_and(|prefix| prefix.ends_with('.'))
    })
}

/// Returns 1 when the hostname matches the built-in tracker list, otherwise 0.
///
/// # Safety
/// The host pointer must reference a valid, NUL-terminated UTF-8 string for this call.
#[no_mangle]
pub unsafe extern "C" fn nova_should_block_host(host: *const c_char) -> u8 {
    if host.is_null() {
        return 0;
    }

    let Ok(value) = CStr::from_ptr(host).to_str() else {
        return 0;
    };

    u8::from(is_tracker_host(value))
}

#[cfg(test)]
mod tests {
    use super::{is_tracker_host, nova_should_block_host};
    use std::ffi::CString;

    #[test]
    fn blocks_exact_tracker_domain() {
        assert!(is_tracker_host("doubleclick.net"));
    }

    #[test]
    fn blocks_tracker_subdomains() {
        assert!(is_tracker_host("stats.google-analytics.com"));
    }

    #[test]
    fn does_not_block_lookalike_domains() {
        assert!(!is_tracker_host("notdoubleclick.net"));
        assert!(!is_tracker_host("doubleclick.net.example.org"));
    }

    #[test]
    fn normalizes_case_and_trailing_dot() {
        assert!(is_tracker_host("ADS-TWITTER.COM."));
    }

    #[test]
    fn allows_regular_hosts() {
        assert!(!is_tracker_host("example.com"));
    }

    #[test]
    fn does_not_match_parent_domain() {
        assert!(!is_tracker_host("notdoubleclick.net"));
        assert!(!is_tracker_host("doubleclick.net.attacker.test"));
    }

    #[test]
    fn ffi_returns_zero_for_null_pointer() {
        // SAFETY: the function explicitly accepts a null pointer and returns zero.
        assert_eq!(unsafe { nova_should_block_host(std::ptr::null()) }, 0);
    }

    #[test]
    fn ffi_matches_known_tracker() {
        let host = CString::new("stats.google-analytics.com").expect("valid test hostname");
        // SAFETY: CString guarantees a valid NUL-terminated UTF-8 string for this call.
        assert_eq!(unsafe { nova_should_block_host(host.as_ptr()) }, 1);
    }

    #[test]
    fn ffi_allows_regular_host() {
        let host = CString::new("example.org").expect("valid test hostname");
        // SAFETY: CString guarantees a valid NUL-terminated UTF-8 string for this call.
        assert_eq!(unsafe { nova_should_block_host(host.as_ptr()) }, 0);
    }
}
